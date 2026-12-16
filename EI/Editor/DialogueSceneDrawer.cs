using System;
using UnityEditor;
using UnityEngine;

namespace DialogueShotDirector.Editor
{
    public enum ShotHandleTool
    {
        Move,
        Rotate
    }

    public class DialogueSceneDrawer
    {
        private const float FrustumNear = 0.18f;
        private const float FrustumFar = 1.35f;
        private const float AspectRatio = 16f / 9f;

        private GUIStyle _shotTagStyle;
        private GUIStyle _bubbleSpeakerStyle;
        private GUIStyle _bubbleBodyStyle;

        public void DrawScene(
            SceneView sceneView,
            DialogueSequenceSO sequence,
            DialogueSceneDirector director,
            int selectedIndex,
            ShotHandleTool handleTool,
            bool showFrustums,
            bool showPath,
            bool showDialogueBubble,
            bool isPreviewPlaying,
            Action<int> onSelectShot,
            Action onShotModified)
        {
            if (sequence == null || sequence.ShotCount == 0) return;

            EnsureStyles();

            if (showPath)
            {
                DrawShotPath(sequence);
            }

            if (showFrustums)
            {
                DrawCameraFrustums(sequence, selectedIndex, isPreviewPlaying, onSelectShot);
            }

            DialogueShot selectedShot = sequence.GetShot(selectedIndex);
            if (selectedShot != null)
            {
                if (!isPreviewPlaying)
                {
                    DrawSelectedShotHandles(sequence, selectedShot, handleTool, onShotModified);
                }

                if (showDialogueBubble)
                {
                    DrawDialogueBubble(sceneView, selectedShot, selectedIndex, sequence.ShotCount, director);
                }
            }
        }

        private void DrawShotPath(DialogueSequenceSO sequence)
        {
            if (sequence.ShotCount < 2) return;

            for (int i = 0; i < sequence.ShotCount - 1; i++)
            {
                DialogueShot from = sequence.GetShot(i);
                DialogueShot to = sequence.GetShot(i + 1);
                if (from == null || to == null) continue;

                Handles.color = to.TransitionType == ShotTransitionType.Blend
                    ? new Color(1f, 0.85f, 0.2f, 0.9f)
                    : new Color(1f, 1f, 1f, 0.5f);

                Handles.DrawDottedLine(from.CameraPosition, to.CameraPosition, 4f);
            }
        }

        private void DrawCameraFrustums(
            DialogueSequenceSO sequence,
            int selectedIndex,
            bool isPreviewPlaying,
            Action<int> onSelectShot)
        {
            for (int i = 0; i < sequence.ShotCount; i++)
            {
                DialogueShot shot = sequence.GetShot(i);
                if (shot == null) continue;

                bool isSelected = i == selectedIndex;

                // Hide the currently viewed camera frustum during playback so it does not obstruct the lens
                if (isPreviewPlaying && isSelected) continue;

                Color color = shot.SpeakerColor;
                color.a = isSelected ? 1f : 0.45f;

                DrawSingleFrustum(shot, color, isSelected);
                DrawShotTag(shot, i, isSelected, onSelectShot);
            }
        }

        private static void DrawSingleFrustum(DialogueShot shot, Color color, bool isSelected)
        {
            Matrix4x4 previousMatrix = Handles.matrix;
            Handles.matrix = Matrix4x4.TRS(shot.CameraPosition, shot.CameraRotation, Vector3.one);

            float halfFovRad = shot.FieldOfView * 0.5f * Mathf.Deg2Rad;
            float tanHalfFov = Mathf.Tan(halfFovRad);

            float nearHeight = FrustumNear * tanHalfFov;
            float nearWidth = nearHeight * AspectRatio;
            float farHeight = FrustumFar * tanHalfFov;
            float farWidth = farHeight * AspectRatio;

            Vector3 nTL = new Vector3(-nearWidth, nearHeight, FrustumNear);
            Vector3 nTR = new Vector3(nearWidth, nearHeight, FrustumNear);
            Vector3 nBR = new Vector3(nearWidth, -nearHeight, FrustumNear);
            Vector3 nBL = new Vector3(-nearWidth, -nearHeight, FrustumNear);

            Vector3 fTL = new Vector3(-farWidth, farHeight, FrustumFar);
            Vector3 fTR = new Vector3(farWidth, farHeight, FrustumFar);
            Vector3 fBR = new Vector3(farWidth, -farHeight, FrustumFar);
            Vector3 fBL = new Vector3(-farWidth, -farHeight, FrustumFar);

            Handles.color = color;

            // Near plane
            Handles.DrawLine(nTL, nTR);
            Handles.DrawLine(nTR, nBR);
            Handles.DrawLine(nBR, nBL);
            Handles.DrawLine(nBL, nTL);

            // Far plane
            Handles.DrawLine(fTL, fTR);
            Handles.DrawLine(fTR, fBR);
            Handles.DrawLine(fBR, fBL);
            Handles.DrawLine(fBL, fTL);

            // Connecting edges
            Handles.DrawLine(nTL, fTL);
            Handles.DrawLine(nTR, fTR);
            Handles.DrawLine(nBR, fBR);
            Handles.DrawLine(nBL, fBL);

            // Camera origin lines
            Handles.DrawLine(Vector3.zero, nTL);
            Handles.DrawLine(Vector3.zero, nTR);
            Handles.DrawLine(Vector3.zero, nBR);
            Handles.DrawLine(Vector3.zero, nBL);

            // Up-indicator triangle on top of frustum
            Vector3 triLeft = new Vector3(-farWidth * 0.35f, farHeight + 0.06f, FrustumFar);
            Vector3 triRight = new Vector3(farWidth * 0.35f, farHeight + 0.06f, FrustumFar);
            Vector3 triTop = new Vector3(0f, farHeight + 0.32f, FrustumFar);

            Color fillColor = color;
            fillColor.a = isSelected ? 0.55f : 0.25f;
            Handles.color = fillColor;
            Handles.DrawAAConvexPolygon(triLeft, triTop, triRight);

            Handles.matrix = previousMatrix;
        }

        private void DrawShotTag(DialogueShot shot, int index, bool isSelected, Action<int> onSelectShot)
        {
            Vector3 anchorPos = shot.CameraPosition;
            float buttonSize = HandleUtility.GetHandleSize(anchorPos) * 0.14f;

            Handles.color = isSelected ? Color.yellow : shot.SpeakerColor;
            if (Handles.Button(anchorPos, shot.CameraRotation, buttonSize, buttonSize * 1.25f, Handles.SphereHandleCap))
            {
                onSelectShot?.Invoke(index);
            }

            Vector3 labelPos = anchorPos + Vector3.up * (buttonSize * 2.2f);
            _shotTagStyle.normal.textColor = isSelected ? Color.yellow : Color.white;
            Handles.Label(labelPos, $"Shot {index + 1}: {shot.SpeakerName}", _shotTagStyle);
        }

        private static void DrawSelectedShotHandles(
            DialogueSequenceSO sequence,
            DialogueShot shot,
            ShotHandleTool handleTool,
            Action onShotModified)
        {
            EditorGUI.BeginChangeCheck();

            if (handleTool == ShotHandleTool.Move)
            {
                Vector3 newPosition = Handles.PositionHandle(shot.CameraPosition, shot.CameraRotation);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(sequence, "Move Dialogue Shot Camera");
                    shot.CameraPosition = newPosition;
                    EditorUtility.SetDirty(sequence);
                    onShotModified?.Invoke();
                }
            }
            else
            {
                Quaternion newRotation = Handles.RotationHandle(shot.CameraRotation, shot.CameraPosition);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(sequence, "Rotate Dialogue Shot Camera");
                    shot.CameraRotation = newRotation;
                    EditorUtility.SetDirty(sequence);
                    onShotModified?.Invoke();
                }
            }
        }

        private void DrawDialogueBubble(
            SceneView sceneView,
            DialogueShot shot,
            int index,
            int totalShots,
            DialogueSceneDirector director)
        {
            SpeakerAnchor speaker = director != null ? director.FindSpeaker(shot.SpeakerName) : null;
            Vector3 worldPos = speaker != null
                ? speaker.BubbleWorldPosition
                : shot.CameraPosition + shot.CameraRotation * (Vector3.forward * 2.2f) + Vector3.up * 0.6f;

            Vector3 guiPoint = HandleUtility.WorldToGUIPointWithDepth(worldPos);
            if (guiPoint.z <= 0f) return;

            float maxBubbleWidth = 280f;
            GUIContent bodyContent = new GUIContent(string.IsNullOrWhiteSpace(shot.DialogueText) ? "(Empty dialogue)" : shot.DialogueText);
            float bodyHeight = _bubbleBodyStyle.CalcHeight(bodyContent, maxBubbleWidth - 22f);
            float bubbleHeight = Mathf.Max(58f, 34f + bodyHeight);

            float x = Mathf.Clamp(guiPoint.x - maxBubbleWidth * 0.5f, 12f, sceneView.position.width - maxBubbleWidth - 12f);
            float y = Mathf.Clamp(guiPoint.y - bubbleHeight - 10f, 12f, sceneView.position.height - bubbleHeight - 36f);

            Rect bubbleRect = new Rect(x, y, maxBubbleWidth, bubbleHeight);
            Rect accentRect = new Rect(x, y, 5f, bubbleHeight);

            Handles.BeginGUI();

            EditorGUI.DrawRect(bubbleRect, new Color(0.08f, 0.09f, 0.12f, 0.9f));
            EditorGUI.DrawRect(accentRect, shot.SpeakerColor);

            _bubbleSpeakerStyle.normal.textColor = shot.SpeakerColor;
            GUI.Label(
                new Rect(x + 12f, y + 6f, maxBubbleWidth - 20f, 20f),
                $"{shot.SpeakerName}  •  Shot {index + 1}/{totalShots}",
                _bubbleSpeakerStyle
            );

            GUI.Label(
                new Rect(x + 12f, y + 26f, maxBubbleWidth - 22f, bodyHeight + 6f),
                bodyContent,
                _bubbleBodyStyle
            );

            Handles.EndGUI();
        }

        private void EnsureStyles()
        {
            if (_shotTagStyle == null)
            {
                _shotTagStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11
                };
            }

            if (_bubbleSpeakerStyle == null)
            {
                _bubbleSpeakerStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = 12
                };
            }

            if (_bubbleBodyStyle == null)
            {
                _bubbleBodyStyle = new GUIStyle(EditorStyles.label)
                {
                    fontSize = 12,
                    wordWrap = true,
                    normal = { textColor = Color.white }
                };
            }
        }
    }
}
