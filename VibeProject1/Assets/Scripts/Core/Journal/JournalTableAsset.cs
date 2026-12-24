using UnityEngine;

namespace Game.Core
{
    /// <summary>Journal.xlsx 임포트 결과(설계 159 §4).</summary>
    public class JournalTableAsset : ScriptableObject
    {
        [SerializeField] private JournalTable table = new();

        public JournalTable Table => table;

        public void Replace(JournalTable source) => table = source;
    }
}
