using System;
using UnityEditor;
using UnityEngine;

namespace DialogueShotDirector.Editor
{
    public class DialogueShotPreviewer
    {
        private bool _isPlaying;
        private int _currentShotIndex;
        private double _lastUpdateTime;
        private float _shotElapsed;
        private float _blendElapsed;
        private bool _isBlending;

        private Vector3 _blendStartPos;
        private Quaternion _blendStartRot;
        private float _blendStartFov;

        public bool IsPlaying => _isPlaying;
        public int CurrentShotIndex => _currentShotIndex;

        public bool CaptureFromSceneView(DialogueShot shot, UnityEngine.Object undoTarget)
        {
            SceneView sceneView = GetActiveSceneView();
            if (shot == null || sceneView == null || sceneView.camera == null)
            {
                return false;
            }

            if (undoTarget != null)
            {
                Undo.RecordObject(undoTarget, "Capture Scene View Shot");
            }

            Transform camTransform = sceneView.camera.transform;
            shot.CameraPosition = camTransform.position;
            shot.CameraRotation = camTransform.rotation;
            shot.FieldOfView = sceneView.cameraSettings != null
                ? sceneView.cameraSettings.fieldOfView
                : sceneView.camera.fieldOfView;

            if (undoTarget != null)
            {
                EditorUtility.SetDirty(undoTarget);
            }

            SceneView.RepaintAll();
            return true;
        }

        public void AlignSceneViewToShot(DialogueShot shot, float focusDistance = 3f)
        {
            SceneView sceneView = GetActiveSceneView();
            if (shot == null || sceneView == null) return;

            ApplyPoseToSceneView(sceneView, shot.CameraPosition, shot.CameraRotation, shot.FieldOfView, focusDistance);
        }

        public void SyncCameraToShot(Camera targetCamera, DialogueShot shot)
        {
            if (targetCamera == null || shot == null) return;

            targetCamera.transform.SetPositionAndRotation(shot.CameraPosition, shot.CameraRotation);
            targetCamera.fieldOfView = shot.FieldOfView;
        }

        public void LookAtSpeaker(DialogueShot shot, SpeakerAnchor speaker, UnityEngine.Object undoTarget)
        {
            if (shot == null || speaker == null) return;

            Vector3 direction = speaker.FocusWorldPosition - shot.CameraPosition;
            if (direction.sqrMagnitude < 0.0001f) return;

            if (undoTarget != null)
            {
                Undo.RecordObject(undoTarget, "Look At Speaker");
            }

            shot.CameraRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);

            if (undoTarget != null)
            {
                EditorUtility.SetDirty(undoTarget);
            }

            SceneView.RepaintAll();
        }

        public void StartPreview(DialogueSequenceSO sequence, int startIndex, Camera syncCamera, bool alignSceneView)
        {
            if (sequence == null || sequence.ShotCount == 0) return;

            _isPlaying = true;
            _currentShotIndex = Mathf.Clamp(startIndex, 0, sequence.ShotCount - 1);
            _shotElapsed = 0f;
            _blendElapsed = 0f;
            _isBlending = false;
            _lastUpdateTime = EditorApplication.timeSinceStartup;

            DialogueShot shot = sequence.GetShot(_currentShotIndex);
            if (shot != null)
            {
                if (alignSceneView)
                {
                    AlignSceneViewToShot(shot);
                }

                SyncCameraToShot(syncCamera, shot);
            }
        }

        public void StopPreview()
        {
            _isPlaying = false;
            _isBlending = false;
            _shotElapsed = 0f;
            _blendElapsed = 0f;
        }

        public void UpdatePreview(
            DialogueSequenceSO sequence,
            Camera syncCamera,
            bool alignSceneView,
            bool loop,
            Action<int> onShotChanged,
            Action onRepaint)
        {
            if (!_isPlaying) return;

            if (sequence == null || sequence.ShotCount == 0 || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                StopPreview();
                onRepaint?.Invoke();
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            float deltaTime = Mathf.Clamp((float)(now - _lastUpdateTime), 0f, 0.1f);
            _lastUpdateTime = now;

            DialogueShot currentShot = sequence.GetShot(_currentShotIndex);
            if (currentShot == null)
            {
                StopPreview();
                onRepaint?.Invoke();
                return;
            }

            if (_isBlending)
            {
                _blendElapsed += deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_blendElapsed / currentShot.BlendDuration));

                Vector3 pos = Vector3.Lerp(_blendStartPos, currentShot.CameraPosition, t);
                Quaternion rot = Quaternion.Slerp(_blendStartRot, currentShot.CameraRotation, t);
                float fov = Mathf.Lerp(_blendStartFov, currentShot.FieldOfView, t);

                if (alignSceneView)
                {
                    SceneView sceneView = GetActiveSceneView();
                    if (sceneView != null)
                    {
                        ApplyPoseToSceneView(sceneView, pos, rot, fov, 3f);
                    }
                }

                if (syncCamera != null)
                {
                    syncCamera.transform.SetPositionAndRotation(pos, rot);
                    syncCamera.fieldOfView = fov;
                }

                if (_blendElapsed >= currentShot.BlendDuration)
                {
                    _isBlending = false;
                }

                SceneView.RepaintAll();
                onRepaint?.Invoke();
                return;
            }

            _shotElapsed += deltaTime;
            if (_shotElapsed >= currentShot.Duration)
            {
                AdvanceToNextShot(sequence, syncCamera, alignSceneView, loop, onShotChanged);
                onRepaint?.Invoke();
            }
        }

        private void AdvanceToNextShot(
            DialogueSequenceSO sequence,
            Camera syncCamera,
            bool alignSceneView,
            bool loop,
            Action<int> onShotChanged)
        {
            DialogueShot previousShot = sequence.GetShot(_currentShotIndex);
            int nextIndex = _currentShotIndex + 1;

            if (nextIndex >= sequence.ShotCount)
            {
                if (loop)
                {
                    nextIndex = 0;
                }
                else
                {
                    StopPreview();
                    return;
                }
            }

            _currentShotIndex = nextIndex;
            _shotElapsed = 0f;

            DialogueShot nextShot = sequence.GetShot(_currentShotIndex);
            onShotChanged?.Invoke(_currentShotIndex);

            if (nextShot == null) return;

            if (nextShot.TransitionType == ShotTransitionType.Blend && previousShot != null)
            {
                _blendStartPos = previousShot.CameraPosition;
                _blendStartRot = previousShot.CameraRotation;
                _blendStartFov = previousShot.FieldOfView;
                _blendElapsed = 0f;
                _isBlending = true;
            }
            else
            {
                _isBlending = false;
                if (alignSceneView)
                {
                    AlignSceneViewToShot(nextShot);
                }

                SyncCameraToShot(syncCamera, nextShot);
            }

            SceneView.RepaintAll();
        }

        private static void ApplyPoseToSceneView(
            SceneView sceneView,
            Vector3 position,
            Quaternion rotation,
            float fov,
            float focusDistance)
        {
            sceneView.orthographic = false;

            if (sceneView.cameraSettings != null)
            {
                sceneView.cameraSettings.fieldOfView = fov;
            }

            sceneView.size = Mathf.Max(0.5f, focusDistance);
            sceneView.rotation = rotation;

            float camDist = sceneView.cameraDistance;
            sceneView.pivot = position + (rotation * Vector3.forward * camDist);
            sceneView.Repaint();
        }

        private static SceneView GetActiveSceneView()
        {
            if (SceneView.lastActiveSceneView != null)
            {
                return SceneView.lastActiveSceneView;
            }

            if (SceneView.sceneViews.Count > 0)
            {
                return SceneView.sceneViews[0] as SceneView;
            }

            return null;
        }
    }
}
