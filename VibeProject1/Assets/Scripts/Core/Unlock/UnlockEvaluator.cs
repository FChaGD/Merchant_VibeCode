using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>"새로 충족된 키" 판정(설계 137 §6.2). 빈 조건은 미정이라 충족으로 보지 않는다 - 조건 모드에서 디버그로만 열린다.</summary>
    public static class UnlockEvaluator
    {
        public static List<string> NewlySatisfied(IReadOnlyList<UnlockRow> rows, UnlockState state, EncounterConditionRegistry registry, EncounterConditionContext context)
        {
            var result = new List<string>();
            if (rows == null) return result;
            foreach (var row in rows)
            {
                if (row == null || string.IsNullOrWhiteSpace(row.Condition) || state.IsUnlocked(row.Key)) continue;
                if (registry.EvaluateAll(EncounterConditionParser.Parse(row.Condition), context)) result.Add(row.Key);
            }
            return result;
        }
    }
}
