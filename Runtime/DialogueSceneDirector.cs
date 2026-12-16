using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueShotDirector
{
    public class DialogueSceneDirector : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DialogueSequenceSO sequence;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private List<SpeakerAnchor> speakers = new List<SpeakerAnchor>();

        [Header("Playback Settings")]
        [SerializeField] private bool playOnStart = true;
        [SerializeField] private bool autoAdvance = true;
        [SerializeField] private bool showRuntimeOverlay = true;

        public event Action<int, DialogueShot> OnShotChanged;
        public event Action OnSequenceCompleted;

        private Coroutine _playbackRoutine;
        private int _currentShotIndex = -1;
        private bool _isPlaying;

        // Cached GUI resources for zero per-frame allocations in OnGUI
        private Texture2D _overlayBackgroundTex;
        private GUIStyle _boxStyle;
        private GUIStyle _speakerStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _buttonStyle;

        public DialogueSequenceSO Sequence
        {
            get => sequence;
            set => sequence = value;
        }

        public Camera TargetCamera => targetCamera != null ? targetCamera : Camera.main;
        public IReadOnlyList<SpeakerAnchor> Speakers => speakers;
        public int CurrentShotIndex => _currentShotIndex;
        public bool IsPlaying => _isPlaying;

        private void Start()
        {
            if (speakers.Count == 0)
            {
                RefreshSceneSpeakers();
            }

            if (playOnStart && sequence != null && sequence.ShotCount > 0)
            {
                PlaySequence();
            }
        }

        private void OnDestroy()
        {
            if (_overlayBackgroundTex != null)
            {
                Destroy(_overlayBackgroundTex);
            }
        }

        public void RefreshSceneSpeakers()
        {
            speakers.Clear();
            SpeakerAnchor[] found = FindObjectsByType<SpeakerAnchor>();
            speakers.AddRange(found);
        }

        public SpeakerAnchor FindSpeaker(string speakerName)
        {
            if (string.IsNullOrWhiteSpace(speakerName)) return null;

            for (int i = 0; i < speakers.Count; i++)
            {
                SpeakerAnchor anchor = speakers[i];
                if (anchor != null && string.Equals(anchor.SpeakerName, speakerName, StringComparison.OrdinalIgnoreCase))
                {
                    return anchor;
                }
            }

            return null;
        }

        public void PlaySequence(int startIndex = 0)
        {
            if (sequence == null || sequence.ShotCount == 0) return;

            StopSequence();
            _isPlaying = true;
            _currentShotIndex = Mathf.Clamp(startIndex, 0, sequence.ShotCount - 1);
            _playbackRoutine = StartCoroutine(RunShotRoutine(_currentShotIndex));
        }

        public void StopSequence()
        {
            if (_playbackRoutine != null)
            {
                StopCoroutine(_playbackRoutine);
                _playbackRoutine = null;
            }

            _isPlaying = false;
            _currentShotIndex = -1;
        }

        public void NextShot()
        {
            if (sequence == null || sequence.ShotCount == 0) return;

            if (_currentShotIndex + 1 < sequence.ShotCount)
            {
                JumpToShot(_currentShotIndex + 1);
            }
            else
            {
                StopSequence();
                OnSequenceCompleted?.Invoke();
            }
        }

        public void PreviousShot()
        {
            if (sequence == null || sequence.ShotCount == 0) return;
            JumpToShot(Mathf.Max(0, _currentShotIndex - 1));
        }

        public void JumpToShot(int index)
        {
            if (sequence == null || index < 0 || index >= sequence.ShotCount) return;

            if (_playbackRoutine != null)
            {
                StopCoroutine(_playbackRoutine);
            }

            _isPlaying = true;
            _currentShotIndex = index;
            _playbackRoutine = StartCoroutine(RunShotRoutine(_currentShotIndex));
        }

        private IEnumerator RunShotRoutine(int shotIndex)
        {
            DialogueShot shot = sequence.GetShot(shotIndex);
            if (shot == null) yield break;

            OnShotChanged?.Invoke(shotIndex, shot);

            Camera cam = TargetCamera;
            if (cam != null)
            {
                if (shot.TransitionType == ShotTransitionType.Blend && shotIndex > 0)
                {
                    yield return BlendCameraToShot(cam, shot);
                }
                else
                {
                    ApplyCameraImmediate(cam, shot);
                }
            }

            if (autoAdvance)
            {
                yield return new WaitForSeconds(shot.Duration);
                NextShot();
            }
        }

        private static void ApplyCameraImmediate(Camera cam, DialogueShot shot)
        {
            cam.transform.SetPositionAndRotation(shot.CameraPosition, shot.CameraRotation);
            cam.fieldOfView = shot.FieldOfView;
        }

        private static IEnumerator BlendCameraToShot(Camera cam, DialogueShot shot)
        {
            Vector3 startPos = cam.transform.position;
            Quaternion startRot = cam.transform.rotation;
            float startFov = cam.fieldOfView;

            float elapsed = 0f;
            float duration = shot.BlendDuration;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));

                cam.transform.SetPositionAndRotation(
                    Vector3.Lerp(startPos, shot.CameraPosition, t),
                    Quaternion.Slerp(startRot, shot.CameraRotation, t)
                );
                cam.fieldOfView = Mathf.Lerp(startFov, shot.FieldOfView, t);

                yield return null;
            }

            ApplyCameraImmediate(cam, shot);
        }

        private void OnGUI()
        {
            if (!showRuntimeOverlay || !_isPlaying || sequence == null) return;

            DialogueShot currentShot = sequence.GetShot(_currentShotIndex);
            if (currentShot == null) return;

            EnsureGuiStyles();

            float width = Mathf.Min(760f, Screen.width - 60f);
            float height = 128f;
            Rect panelRect = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 24f, width, height);

            GUI.Box(panelRect, GUIContent.none, _boxStyle);

            Color previousColor = _speakerStyle.normal.textColor;
            _speakerStyle.normal.textColor = currentShot.SpeakerColor;
            GUI.Label(
                new Rect(panelRect.x + 20f, panelRect.y + 12f, width - 220f, 26f),
                $"{currentShot.SpeakerName}   (Shot {_currentShotIndex + 1}/{sequence.ShotCount})",
                _speakerStyle
            );
            _speakerStyle.normal.textColor = previousColor;

            GUI.Label(
                new Rect(panelRect.x + 20f, panelRect.y + 42f, width - 40f, 72f),
                currentShot.DialogueText,
                _bodyStyle
            );

            if (GUI.Button(new Rect(panelRect.xMax - 185f, panelRect.y + 12f, 80f, 24f), "< Prev", _buttonStyle))
            {
                PreviousShot();
            }

            if (GUI.Button(new Rect(panelRect.xMax - 95f, panelRect.y + 12f, 80f, 24f), "Next >", _buttonStyle))
            {
                NextShot();
            }
        }

        private void EnsureGuiStyles()
        {
            if (_overlayBackgroundTex == null)
            {
                _overlayBackgroundTex = new Texture2D(1, 1);
                _overlayBackgroundTex.SetPixel(0, 0, new Color(0.08f, 0.09f, 0.12f, 0.88f));
                _overlayBackgroundTex.Apply();
            }

            if (_boxStyle == null)
            {
                _boxStyle = new GUIStyle(GUI.skin.box)
                {
                    normal = { background = _overlayBackgroundTex }
                };
            }

            if (_speakerStyle == null)
            {
                _speakerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16,
                    fontStyle = FontStyle.Bold
                };
            }

            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 15,
                    wordWrap = true,
                    normal = { textColor = Color.white }
                };
            }

            if (_buttonStyle == null)
            {
                _buttonStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 12
                };
            }
        }
    }
}
