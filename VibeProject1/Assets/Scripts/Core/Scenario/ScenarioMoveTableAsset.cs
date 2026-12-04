using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>ScenarioMove.xlsx 임포트 결과(설계 138 §3).</summary>
    public class ScenarioMoveTableAsset : ScriptableObject
    {
        [SerializeField] private List<ScenarioMoveRow> rows = new();

        public IReadOnlyList<ScenarioMoveRow> Rows => rows;

        public void ReplaceAll(IReadOnlyList<ScenarioMoveRow> source) => rows = new List<ScenarioMoveRow>(source);

        public bool TryGet(int id, out ScenarioMoveRow row)
        {
            foreach (var candidate in rows)
            {
                if (candidate.Id != id) continue;
                row = candidate;
                return true;
            }
            row = null;
            return false;
        }
    }
}
