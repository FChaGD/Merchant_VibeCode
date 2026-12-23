using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 회복 우선순위(기획 156 §5) - 체력 비율이 가장 낮은 아군. 우선 역할군을 주면 그 역할군의 다친 아군을 먼저 보고, 없을 때만 나머지에서 고른다
    /// (전열 우선·원거리 우선). 세 후보가 "먼저 보는 역할군"만 달라 한 클래스로 둔다. 후보는 HealerTactics가 이미 다친 아군만 넘긴다.
    /// </summary>
    public sealed class LowestHpRatioAllyTargetSelector : ITargetSelector
    {
        private readonly string preferredRoleGroup;

        public LowestHpRatioAllyTargetSelector(string preferredRoleGroup = null)
        {
            this.preferredRoleGroup = preferredRoleGroup;
        }

        public IDamageable Select(Vector2 selfPosition, IReadOnlyList<IDamageable> candidates)
        {
            IDamageable best = null;
            var bestPreferred = false;
            var bestRatio = float.MaxValue;
            foreach (var candidate in candidates)
            {
                var preferred = preferredRoleGroup != null && candidate is IBattleCombatant ally && ally.RoleGroup == preferredRoleGroup;
                var ratio = candidate.CurrentHp / candidate.MaxHp;
                if (best != null && (preferred == bestPreferred ? ratio >= bestRatio : bestPreferred)) continue;
                best = candidate;
                bestPreferred = preferred;
                bestRatio = ratio;
            }
            return best;
        }
    }
}
