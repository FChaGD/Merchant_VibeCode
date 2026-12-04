using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>Unlock.xlsx 임포트 결과(설계 137 §5). Play 중 재임포트하면 Replaced로 알려 즉시 재판정하게 한다(§6.4).</summary>
    public class UnlockTableAsset : ScriptableObject
    {
        [SerializeField] private List<UnlockRow> rows = new();

        public IReadOnlyList<UnlockRow> Rows => rows;

        public event Action Replaced;

        public void ReplaceAll(IReadOnlyList<UnlockRow> source)
        {
            rows = new List<UnlockRow>(source);
            Replaced?.Invoke();
        }
    }
}
