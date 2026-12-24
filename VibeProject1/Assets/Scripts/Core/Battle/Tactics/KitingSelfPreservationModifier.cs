using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// SelfPreservation.Kiting(원거리딜러) - 적이 사거리의 근접 구간(TacticsTuning.
    /// KitingProximityRangeRatio) 이내로 접근하면 유지사격하며 반대 방향으로 물러난다
    /// (Docs/기획/시스템/12번 §3.3). HP와 무관하게 항상 반응하므로 NotifyDamaged는 no-op.
    /// 치유사(거리 유지)는 해제 거리를 더 둔다 - 물러날 때와 아닐 때의 목적지가 서로 달라, 경계에 선 적 때문에 매 틱 번갈아 켜지면 떤다.
    /// </summary>
    public class KitingSelfPreservationModifier : ISelfPreservationModifier
    {
        private readonly float releaseMargin;
        private bool isKiting;

        public KitingSelfPreservationModifier(float releaseMargin = 0f) => this.releaseMargin = releaseMargin;

        public void NotifyDamaged(float amount, float currentHpRatio)
        {
        }

        public bool TryGetOverrideMovement(float deltaTime, Vector2 selfPosition, IDamageable target, float range, out Vector2 destination)
        {
            var toTarget = target.Position - selfPosition;
            var distance = toTarget.magnitude;
            var tooCloseDistance = range * TacticsTuning.KitingProximityRangeRatio;

            isKiting = distance < tooCloseDistance + (isKiting ? releaseMargin : 0f);
            if (!isKiting)
            {
                destination = default;
                return false;
            }

            var awayDirection = distance > 0.0001f ? -toTarget / distance : Vector2.zero;
            destination = selfPosition + awayDirection * range;
            return true;
        }
    }
}
