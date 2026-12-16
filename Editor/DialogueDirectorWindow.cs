using UnityEditor;
using UnityEngine;

namespace DialogueShotDirector.Editor
{
    public class DialogueDirectorWindow : EditorWindow
    {
        private DialogueSequenceSO _sequence;
        private DialogueSceneDirector _sceneDirector;

        private readonly DialogueShotPreviewer _previewer = new DialogueShotPreviewer();
        private readonly DialogueSceneDrawer _sceneDrawer = new DialogueSceneDrawer();

        private int _selectedShotIndex = -1;
        private ShotHandleTool _handleTool = ShotHandleTool.Move;

        private bool _showFrustums = true;
        private bool _showPath = true;
        private bool _showBubbles = true;
        private bool _syncMainCamera = true;
        private bool _alignSceneViewOnSelect = false;
        private bool _loopPreview = false;

        private Vector2 _shotListScroll;
        private Vector2 _inspectorScroll;

        [MenuItem("Window/ISIL/3D Dialogue & Shot Director")]
        public static void OpenWindow()
        {
            DialogueDirectorWindow window = GetWindow<DialogueDirectorWindow>("3D Dialogue Director");
            window.minSize = new Vector2(720f, 440f);
            window.Show();
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.update += OnEditorUpdate;
            Undo.undoRedoPerformed += OnUndoRedo;

            AutoLinkSceneDirector();
        }

        private void OnDisable()
        {
            _previewer.StopPreview();
            SceneView.duringSceneGui -= OnSceneGUI;
            EditorApplication.update -= OnEditorUpdate;
            Undo.undoRedoPerformed -= OnUndoRedo;
        }

        private void OnUndoRedo()
        {
            ClampSelectedIndex();
            SyncMainCameraIfNeeded();
            Repaint();
            SceneView.RepaintAll();
        }

        private void OnEditorUpdate()
        {
            if (!_previewer.IsPlaying) return;

            Camera syncCam = _syncMainCamera && _sceneDirector != null ? _sceneDirector.TargetCamera : null;

            _previewer.UpdatePreview(
                _sequence,
                syncCam,
                alignSceneView: true,
                loop: _loopPreview,
                onShotChanged: index =>
                {
                    _selectedShotIndex = index;
                    Repaint();
                },
                onRepaint: Repaint
            );
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (_sequence == null) return;

            _sceneDrawer.DrawScene(
                sceneView,
                _sequence,
                _sceneDirector,
                _selectedShotIndex,
                _handleTool,
                _showFrustums,
                _showPath,
                _showBubbles,
                _previewer.IsPlaying,
                onSelectShot: SelectShot,
                onShotModified: () =>
                {
                    SyncMainCameraIfNeeded();
                    Repaint();
                }
            );
        }

        private void OnGUI()
        {
            DrawHeaderBar();
            DrawToolbar();

            if (_sequence == null)
            {
                DrawEmptySequenceState();
                return;
            }

            ClampSelectedIndex();

            EditorGUILayout.BeginHorizontal();
            DrawShotListPanel();
            DrawShotInspectorPanel();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawHeaderBar()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            DialogueSequenceSO newSequence = (DialogueSequenceSO)EditorGUILayout.ObjectField(
                "Dialogue Sequence",
                _sequence,
                typeof(DialogueSequenceSO),
                false
            );

            if (newSequence != _sequence)
            {
                _previewer.StopPreview();
                _sequence = newSequence;
                _selectedShotIndex = _sequence != null && _sequence.ShotCount > 0 ? 0 : -1;

                if (_sceneDirector != null && _sequence != null)
                {
                    Undo.RecordObject(_sceneDirector, "Assign Dialogue Sequence");
                    _sceneDirector.Sequence = _sequence;
                    EditorUtility.SetDirty(_sceneDirector);
                }

                SceneView.RepaintAll();
            }

            if (GUILayout.Button("New Sequence", GUILayout.Width(110f)))
            {
                CreateNewSequenceAsset();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            _sceneDirector = (DialogueSceneDirector)EditorGUILayout.ObjectField(
                "Scene Director",
                _sceneDirector,
                typeof(DialogueSceneDirector),
                true
            );

            if (GUILayout.Button("Find in Scene", GUILayout.Width(110f)))
            {
                AutoLinkSceneDirector(forceRefresh: true);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            GUI.enabled = _sequence != null && _sequence.ShotCount > 0;

            string playLabel = _previewer.IsPlaying ? "■ Stop Preview" : "▶ Play Preview";
            Color prevBg = GUI.backgroundColor;
            if (_previewer.IsPlaying)
            {
                GUI.backgroundColor = new Color(1f, 0.45f, 0.45f);
            }

            if (GUILayout.Button(playLabel, EditorStyles.toolbarButton, GUILayout.Width(105f)))
            {
                TogglePreview();
            }
            GUI.backgroundColor = prevBg;

            if (GUILayout.Button("< Prev", EditorStyles.toolbarButton, GUILayout.Width(55f)))
            {
                NavigateShot(-1);
            }

            if (GUILayout.Button("Next >", EditorStyles.toolbarButton, GUILayout.Width(55f)))
            {
                NavigateShot(1);
            }

            _loopPreview = GUILayout.Toggle(_loopPreview, "Loop", EditorStyles.toolbarButton, GUILayout.Width(45f));

            GUILayout.Space(8f);

            EditorGUI.BeginChangeCheck();

            _handleTool = (ShotHandleTool)GUILayout.Toolbar(
                (int)_handleTool,
                new[] { "Move Handle", "Rotate Handle" },
                EditorStyles.toolbarButton,
                GUILayout.Width(185f)
            );

            GUILayout.FlexibleSpace();

            _showFrustums = GUILayout.Toggle(_showFrustums, "Cones", EditorStyles.toolbarButton, GUILayout.Width(50f));
            _showPath = GUILayout.Toggle(_showPath, "Path", EditorStyles.toolbarButton, GUILayout.Width(42f));
            _showBubbles = GUILayout.Toggle(_showBubbles, "Bubbles", EditorStyles.toolbarButton, GUILayout.Width(58f));

            bool previousSync = _syncMainCamera;
            _syncMainCamera = GUILayout.Toggle(_syncMainCamera, "Sync Game Cam", EditorStyles.toolbarButton, GUILayout.Width(102f));

            if (EditorGUI.EndChangeCheck())
            {
                if (!previousSync && _syncMainCamera)
                {
                    SyncMainCameraIfNeeded();
                }

                SceneView.RepaintAll();
            }

            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
        }

        private void DrawEmptySequenceState()
        {
            GUILayout.FlexibleSpace();
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(380f));
            EditorGUILayout.LabelField("No Dialogue Sequence Assigned", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Assign an existing DialogueSequenceSO asset above or create a new one to start directing shots in 3D.",
                EditorStyles.wordWrappedLabel
            );
            EditorGUILayout.Space(8f);

            if (GUILayout.Button("Create New Dialogue Sequence", GUILayout.Height(30f)))
            {
                CreateNewSequenceAsset();
            }
            EditorGUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
        }

        private void DrawShotListPanel()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(250f), GUILayout.ExpandHeight(true));

            EditorGUILayout.LabelField($"Shots ({_sequence.ShotCount})", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Capture New Shot", GUILayout.Height(26f)))
            {
                AddNewShot(captureFromCurrentView: true);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            _alignSceneViewOnSelect = EditorGUILayout.ToggleLeft("Jump Scene View on Select", _alignSceneViewOnSelect);
            EditorGUILayout.Space(4f);

            _shotListScroll = EditorGUILayout.BeginScrollView(_shotListScroll);

            for (int i = 0; i < _sequence.ShotCount; i++)
            {
                DialogueShot shot = _sequence.GetShot(i);
                if (shot == null) continue;

                DrawShotRow(i, shot);
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawShotRow(int index, DialogueShot shot)
        {
            bool isSelected = index == _selectedShotIndex;
            Rect rowRect = EditorGUILayout.BeginHorizontal(GUILayout.Height(36f));

            Color bgColor = isSelected
                ? new Color(0.22f, 0.42f, 0.68f, 0.45f)
                : new Color(0f, 0f, 0f, 0.14f);
            EditorGUI.DrawRect(rowRect, bgColor);
            EditorGUI.DrawRect(new Rect(rowRect.x, rowRect.y, 4f, rowRect.height), shot.SpeakerColor);

            GUILayout.Space(6f);

            string previewText = string.IsNullOrWhiteSpace(shot.DialogueText)
                ? "(No dialogue)"
                : shot.DialogueText.Replace("\n", " ");
            if (previewText.Length > 26)
            {
                previewText = previewText.Substring(0, 26) + "...";
            }

            GUIStyle btnStyle = new GUIStyle(EditorStyles.label)
            {
                richText = true,
                alignment = TextAnchor.MiddleLeft
            };

            if (GUILayout.Button($"<b>#{index + 1} {shot.SpeakerName}</b>\n<size=10>{previewText}</size>", btnStyle, GUILayout.ExpandWidth(true), GUILayout.Height(34f)))
            {
                SelectShot(index);
            }

            if (GUILayout.Button("▲", GUILayout.Width(22f), GUILayout.Height(24f)) && index > 0)
            {
                MoveShot(index, index - 1);
            }

            if (GUILayout.Button("▼", GUILayout.Width(22f), GUILayout.Height(24f)) && index < _sequence.ShotCount - 1)
            {
                MoveShot(index, index + 1);
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(2f);
        }

        private void DrawShotInspectorPanel()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

            DialogueShot shot = _sequence.GetShot(_selectedShotIndex);
            if (shot == null)
            {
                EditorGUILayout.HelpBox("Click '+ Capture New Shot' to create your first camera angle and dialogue line.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            _inspectorScroll = EditorGUILayout.BeginScrollView(_inspectorScroll);

            // Header + Delete
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Shot {_selectedShotIndex + 1} Settings", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Duplicate", GUILayout.Width(75f)))
            {
                DuplicateSelectedShot();
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndScrollView();
                EditorGUILayout.EndVertical();
                return;
            }

            Color prevColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.95f, 0.4f, 0.4f);
            if (GUILayout.Button("Delete", GUILayout.Width(65f)))
            {
                DeleteSelectedShot();
                GUI.backgroundColor = prevColor;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndScrollView();
                EditorGUILayout.EndVertical();
                return;
            }
            GUI.backgroundColor = prevColor;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);

            // Camera Quick Actions
            EditorGUILayout.LabelField("Camera Directing Actions", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Capture Scene View", GUILayout.Height(28f)))
            {
                _previewer.CaptureFromSceneView(shot, _sequence);
                SyncMainCameraIfNeeded();
            }

            if (GUILayout.Button("Jump Scene View Here", GUILayout.Height(28f)))
            {
                _previewer.AlignSceneViewToShot(shot);
                SyncMainCameraIfNeeded();
            }

            SpeakerAnchor matchedSpeaker = _sceneDirector != null ? _sceneDirector.FindSpeaker(shot.SpeakerName) : null;
            GUI.enabled = matchedSpeaker != null;
            if (GUILayout.Button("Look At Speaker", GUILayout.Height(28f)))
            {
                _previewer.LookAtSpeaker(shot, matchedSpeaker, _sequence);
                SyncMainCameraIfNeeded();
            }
            GUI.enabled = true;

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(10f);

            // Dialogue Fields
            EditorGUILayout.LabelField("Dialogue Data", EditorStyles.boldLabel);
            DrawSpeakerQuickPicker(shot);

            EditorGUI.BeginChangeCheck();
            string speakerName = EditorGUILayout.TextField("Speaker Name", shot.SpeakerName);
            Color speakerColor = EditorGUILayout.ColorField("Speaker Color", shot.SpeakerColor);

            EditorGUILayout.LabelField("Dialogue Text");
            string dialogueText = EditorGUILayout.TextArea(shot.DialogueText, GUILayout.MinHeight(58f));
            float duration = EditorGUILayout.FloatField("Duration (sec)", shot.Duration);

            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("Camera Framing & Transition", EditorStyles.boldLabel);

            Vector3 camPos = EditorGUILayout.Vector3Field("Camera Position", shot.CameraPosition);
            Vector3 camEuler = EditorGUILayout.Vector3Field("Camera Rotation", shot.CameraRotation.eulerAngles);
            float fov = EditorGUILayout.Slider("Field of View", shot.FieldOfView, DialogueShot.MinFov, DialogueShot.MaxFov);
            ShotTransitionType transition = (ShotTransitionType)EditorGUILayout.EnumPopup("Transition Type", shot.TransitionType);

            float blendDuration = shot.BlendDuration;
            if (transition == ShotTransitionType.Blend)
            {
                blendDuration = EditorGUILayout.FloatField("Blend Duration (sec)", shot.BlendDuration);
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_sequence, "Edit Dialogue Shot");
                shot.SpeakerName = speakerName;
                shot.SpeakerColor = speakerColor;
                shot.DialogueText = dialogueText;
                shot.Duration = duration;
                shot.CameraPosition = camPos;
                shot.CameraRotation = Quaternion.Euler(camEuler);
                shot.FieldOfView = fov;
                shot.TransitionType = transition;
                shot.BlendDuration = blendDuration;

                EditorUtility.SetDirty(_sequence);
                SyncMainCameraIfNeeded();
                SceneView.RepaintAll();
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawSpeakerQuickPicker(DialogueShot shot)
        {
            if (_sceneDirector == null) return;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Scene NPCs");

            if (_sceneDirector.Speakers.Count == 0)
            {
                if (GUILayout.Button("Refresh Scene Speakers"))
                {
                    _sceneDirector.RefreshSceneSpeakers();
                }
            }
            else
            {
                for (int i = 0; i < _sceneDirector.Speakers.Count; i++)
                {
                    SpeakerAnchor anchor = _sceneDirector.Speakers[i];
                    if (anchor == null) continue;

                    if (GUILayout.Button(anchor.SpeakerName, EditorStyles.miniButton))
                    {
                        Undo.RecordObject(_sequence, "Assign Speaker Anchor");
                        shot.SpeakerName = anchor.SpeakerName;
                        shot.SpeakerColor = anchor.AccentColor;
                        EditorUtility.SetDirty(_sequence);
                        SceneView.RepaintAll();
                    }
                }

                if (GUILayout.Button("↻", EditorStyles.miniButton, GUILayout.Width(24f)))
                {
                    _sceneDirector.RefreshSceneSpeakers();
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        private void SelectShot(int index)
        {
            if (_sequence == null || index < 0 || index >= _sequence.ShotCount) return;

            _previewer.StopPreview();
            _selectedShotIndex = index;

            DialogueShot shot = _sequence.GetShot(index);
            if (_alignSceneViewOnSelect)
            {
                _previewer.AlignSceneViewToShot(shot);
            }

            SyncMainCameraIfNeeded();
            Repaint();
            SceneView.RepaintAll();
        }

        private void NavigateShot(int step)
        {
            if (_sequence == null || _sequence.ShotCount == 0) return;

            int targetIndex = Mathf.Clamp(_selectedShotIndex + step, 0, _sequence.ShotCount - 1);
            _previewer.StopPreview();
            _selectedShotIndex = targetIndex;

            DialogueShot shot = _sequence.GetShot(targetIndex);
            _previewer.AlignSceneViewToShot(shot);
            SyncMainCameraIfNeeded();

            Repaint();
            SceneView.RepaintAll();
        }

        private void TogglePreview()
        {
            if (_previewer.IsPlaying)
            {
                _previewer.StopPreview();
            }
            else
            {
                int startIndex = _selectedShotIndex >= 0 ? _selectedShotIndex : 0;
                Camera syncCam = _syncMainCamera && _sceneDirector != null ? _sceneDirector.TargetCamera : null;
                _previewer.StartPreview(_sequence, startIndex, syncCam, alignSceneView: true);
                _selectedShotIndex = _previewer.CurrentShotIndex;
            }

            Repaint();
            SceneView.RepaintAll();
        }

        private void AddNewShot(bool captureFromCurrentView)
        {
            Undo.RecordObject(_sequence, "Add Dialogue Shot");

            DialogueShot newShot = new DialogueShot
            {
                SpeakerName = $"NPC {_sequence.ShotCount + 1}",
                DialogueText = "Write dialogue line here..."
            };

            if (captureFromCurrentView)
            {
                _previewer.CaptureFromSceneView(newShot, undoTarget: null);
            }

            _sequence.AddShot(newShot);
            _selectedShotIndex = _sequence.ShotCount - 1;

            EditorUtility.SetDirty(_sequence);
            SyncMainCameraIfNeeded();
            SceneView.RepaintAll();
        }

        private void DuplicateSelectedShot()
        {
            DialogueShot source = _sequence.GetShot(_selectedShotIndex);
            if (source == null) return;

            Undo.RecordObject(_sequence, "Duplicate Dialogue Shot");

            DialogueShot copy = new DialogueShot
            {
                SpeakerName = source.SpeakerName,
                DialogueText = source.DialogueText,
                SpeakerColor = source.SpeakerColor,
                Duration = source.Duration,
                CameraPosition = source.CameraPosition + Vector3.right * 0.5f,
                CameraRotation = source.CameraRotation,
                FieldOfView = source.FieldOfView,
                TransitionType = source.TransitionType,
                BlendDuration = source.BlendDuration
            };

            _sequence.AddShot(copy);
            _selectedShotIndex = _sequence.ShotCount - 1;

            EditorUtility.SetDirty(_sequence);
            SceneView.RepaintAll();
        }

        private void DeleteSelectedShot()
        {
            if (_selectedShotIndex < 0 || _selectedShotIndex >= _sequence.ShotCount) return;

            _previewer.StopPreview();
            Undo.RecordObject(_sequence, "Delete Dialogue Shot");
            _sequence.RemoveShotAt(_selectedShotIndex);
            ClampSelectedIndex();

            EditorUtility.SetDirty(_sequence);
            SceneView.RepaintAll();
        }

        private void MoveShot(int fromIndex, int toIndex)
        {
            Undo.RecordObject(_sequence, "Reorder Dialogue Shot");
            _sequence.MoveShot(fromIndex, toIndex);
            _selectedShotIndex = toIndex;
            EditorUtility.SetDirty(_sequence);
            SceneView.RepaintAll();
        }

        private void CreateNewSequenceAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Dialogue Sequence",
                "NewDialogueSequence",
                "asset",
                "Choose where to save the Dialogue Sequence asset."
            );

            if (string.IsNullOrEmpty(path)) return;

            DialogueSequenceSO asset = CreateInstance<DialogueSequenceSO>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            _sequence = asset;
            _selectedShotIndex = -1;

            if (_sceneDirector != null)
            {
                Undo.RecordObject(_sceneDirector, "Assign New Dialogue Sequence");
                _sceneDirector.Sequence = asset;
                EditorUtility.SetDirty(_sceneDirector);
            }

            EditorGUIUtility.PingObject(asset);
        }

        private void AutoLinkSceneDirector(bool forceRefresh = false)
        {
            if (_sceneDirector == null || forceRefresh)
            {
                _sceneDirector = FindAnyObjectByType<DialogueSceneDirector>();
            }

            if (_sceneDirector != null)
            {
                _sceneDirector.RefreshSceneSpeakers();

                if (_sequence == null && _sceneDirector.Sequence != null)
                {
                    _sequence = _sceneDirector.Sequence;
                    _selectedShotIndex = _sequence.ShotCount > 0 ? 0 : -1;
                }
            }
        }

        private void SyncMainCameraIfNeeded()
        {
            if (!_syncMainCamera || _sceneDirector == null || _sequence == null) return;

            DialogueShot shot = _sequence.GetShot(_selectedShotIndex);
            _previewer.SyncCameraToShot(_sceneDirector.TargetCamera, shot);
        }

        private void ClampSelectedIndex()
        {
            if (_sequence == null || _sequence.ShotCount == 0)
            {
                _selectedShotIndex = -1;
            }
            else if (_selectedShotIndex < 0 || _selectedShotIndex >= _sequence.ShotCount)
            {
                _selectedShotIndex = Mathf.Clamp(_selectedShotIndex, 0, _sequence.ShotCount - 1);
            }
        }
    }
}
