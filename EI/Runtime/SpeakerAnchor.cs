using UnityEngine;

namespace DialogueShotDirector
{
    public class SpeakerAnchor : MonoBehaviour
    {
        [SerializeField] private string speakerName = string.Empty;
        [SerializeField] private Vector3 bubbleOffset = new Vector3(0f, 2.2f, 0f);
        [SerializeField] private Color accentColor = new Color(0.25f, 0.75f, 1f, 1f);

        public string SpeakerName => string.IsNullOrWhiteSpace(speakerName) ? gameObject.name : speakerName;
        public Vector3 BubbleOffset => bubbleOffset;
        public Color AccentColor => accentColor;

        public Vector3 BubbleWorldPosition => transform.position + bubbleOffset;
        public Vector3 FocusWorldPosition => transform.position + Vector3.up * (bubbleOffset.y * 0.72f);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = accentColor;
            Gizmos.DrawLine(transform.position, BubbleWorldPosition);
            Gizmos.DrawWireSphere(BubbleWorldPosition, 0.16f);
        }
    }
}
