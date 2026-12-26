using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 점수가 가장 높은 적을 고르는 기준의 공통 처리. 점수가 같으면 가까운 적을 고른다 - 같은 종류의 적은 점수가 모두 같아, 거리를 보지 않으면
    /// 목록의 첫 적을 고르느라 옆의 적을 두고 먼 적에게 간다(설계 163 §2).
    /// </summary>
    public abstract class RankedTargetSelector : IEnemyTargetSelector
    {
        protected abstract float Score(IDamageable candidate);
        /// <summary>이만큼 낮은 점수까지 동급으로 본다. 대상을 바꿀지 정할 때만 쓴다.</summary>
        protected virtual float EqualRankMargin => 0f;

        public IDamageable Select(Vector2 selfPosition, IReadOnlyList<IDamageable> recognizedCandidates)
        {
            IDamageable best = null;
            var bestScore = float.NegativeInfinity;
            var bestSqrDistance = float.MaxValue;
            foreach (var candidate in recognizedCandidates)
            {
                if (!candidate.IsAlive) continue;
                var score = Score(candidate);
                if (score < bestScore) continue;
                var sqrDistance = (candidate.Position - selfPosition).sqrMagnitude;
                if (score == bestScore && sqrDistance >= bestSqrDistance) continue;
                best = candidate;
                bestScore = score;
                bestSqrDistance = sqrDistance;
            }
            return best;
        }

        public bool IsAtLeastAsGood(IDamageable candidate, IDamageable current) => Score(candidate) >= Score(current) - EqualRankMargin;
    }
}
