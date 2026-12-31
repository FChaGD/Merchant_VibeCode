using UnityEngine;

namespace Game.Core
{
    /// <summary>Probe.xlsx 임포트 결과(설계 177 §2).</summary>
    public class ProbeTableAsset : ScriptableObject
    {
        [SerializeField] private ProbeTable table = new();

        public ProbeTable Table => table;

        public void Replace(ProbeTable source) => table = source;
    }
}
