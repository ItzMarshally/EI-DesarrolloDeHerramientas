using System.Collections.Generic;
using UnityEngine;

namespace DialogueShotDirector
{
    [CreateAssetMenu(fileName = "NewDialogueSequence", menuName = "Dialogue Shot Director/Dialogue Sequence")]
    public class DialogueSequenceSO : ScriptableObject
    {
        [SerializeField] private string sequenceTitle = "New Dialogue Sequence";
        [SerializeField] private List<DialogueShot> shots = new List<DialogueShot>();

        public string SequenceTitle
        {
            get => sequenceTitle;
            set => sequenceTitle = value;
        }

        public IReadOnlyList<DialogueShot> Shots => shots;
        public int ShotCount => shots.Count;

        public DialogueShot GetShot(int index)
        {
            if (index < 0 || index >= shots.Count)
            {
                return null;
            }

            return shots[index];
        }

        public void AddShot(DialogueShot shot)
        {
            if (shot == null) return;
            shot.EnsureValidData();
            shots.Add(shot);
        }

        public void RemoveShotAt(int index)
        {
            if (index < 0 || index >= shots.Count) return;
            shots.RemoveAt(index);
        }

        public void MoveShot(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || fromIndex >= shots.Count) return;
            if (toIndex < 0 || toIndex >= shots.Count || fromIndex == toIndex) return;

            DialogueShot item = shots[fromIndex];
            shots.RemoveAt(fromIndex);
            shots.Insert(toIndex, item);
        }

        private void OnValidate()
        {
            if (shots == null) return;

            for (int i = 0; i < shots.Count; i++)
            {
                shots[i]?.EnsureValidData();
            }
        }
    }
}
