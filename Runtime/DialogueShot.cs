using System;
using UnityEngine;

namespace DialogueShotDirector
{
    public enum ShotTransitionType
    {
        Cut,
        Blend
    }

    [Serializable]
    public class DialogueShot
    {
        public const float MinDuration = 0.5f;
        public const float MinFov = 15f;
        public const float MaxFov = 110f;
        public const float MinBlendDuration = 0.1f;

        [SerializeField] private string speakerName = "NPC";
        [SerializeField, TextArea(2, 4)] private string dialogueText = "Enter dialogue line here...";
        [SerializeField] private Color speakerColor = new Color(0.25f, 0.75f, 1f, 1f);
        [SerializeField] private float duration = 3.5f;

        [Header("Camera Shot")]
        [SerializeField] private Vector3 cameraPosition = new Vector3(0f, 1.8f, -4f);
        [SerializeField] private Quaternion cameraRotation = Quaternion.identity;
        [SerializeField] private float fieldOfView = 60f;
        [SerializeField] private ShotTransitionType transitionType = ShotTransitionType.Cut;
        [SerializeField] private float blendDuration = 0.8f;

        public string SpeakerName
        {
            get => speakerName;
            set => speakerName = value;
        }

        public string DialogueText
        {
            get => dialogueText;
            set => dialogueText = value;
        }

        public Color SpeakerColor
        {
            get => speakerColor;
            set => speakerColor = value;
        }

        public float Duration
        {
            get => duration;
            set => duration = Mathf.Max(MinDuration, value);
        }

        public Vector3 CameraPosition
        {
            get => cameraPosition;
            set => cameraPosition = value;
        }

        public Quaternion CameraRotation
        {
            get => GetSafeRotation();
            set => cameraRotation = NormalizeOrIdentity(value);
        }

        public float FieldOfView
        {
            get => fieldOfView;
            set => fieldOfView = Mathf.Clamp(value, MinFov, MaxFov);
        }

        public ShotTransitionType TransitionType
        {
            get => transitionType;
            set => transitionType = value;
        }

        public float BlendDuration
        {
            get => blendDuration;
            set => blendDuration = Mathf.Max(MinBlendDuration, value);
        }

        public void EnsureValidData()
        {
            duration = Mathf.Max(MinDuration, duration);
            fieldOfView = Mathf.Clamp(fieldOfView, MinFov, MaxFov);
            blendDuration = Mathf.Max(MinBlendDuration, blendDuration);
            cameraRotation = NormalizeOrIdentity(cameraRotation);
        }

        private Quaternion GetSafeRotation()
        {
            return NormalizeOrIdentity(cameraRotation);
        }

        private static Quaternion NormalizeOrIdentity(Quaternion rotation)
        {
            float sqrMag = rotation.x * rotation.x +
                           rotation.y * rotation.y +
                           rotation.z * rotation.z +
                           rotation.w * rotation.w;

            return sqrMag < 0.0001f ? Quaternion.identity : rotation.normalized;
        }
    }
}