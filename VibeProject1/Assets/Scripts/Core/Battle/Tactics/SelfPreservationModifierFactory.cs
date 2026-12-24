using System;

namespace Game.Core
{
    /// <summary>SelfPreservation→구현체 매핑(OCP, Docs/설계/12번 §7).</summary>
    public static class SelfPreservationModifierFactory
    {
        public static ISelfPreservationModifier Create(string selfPreservation)
        {
            return selfPreservation switch
            {
                "Resilient" => new ResilientSelfPreservationModifier(),
                // 지원가(기획 156 §5) - 동작은 위·아래와 같고, 공격하지 않는 유닛이라 표시 이름("…후 공격")만 달라 Id를 따로 둔다.
                "HealFirst" => new ResilientSelfPreservationModifier(),
                "KeepDistance" => new KitingSelfPreservationModifier(TacticsTuning.HealerRetreatReleaseMarginMeters),
                "FallBackOnHit" => new RetreatOnHitSelfPreservationModifier(),
                "FallBackOnHeavyDamage" => new FallBackOnHeavyDamageSelfPreservationModifier(),
                "Kiting" => new KitingSelfPreservationModifier(),
                "RetreatOnHit" => new RetreatOnHitSelfPreservationModifier(),
                _ => throw new ArgumentOutOfRangeException(nameof(selfPreservation), selfPreservation, null),
            };
        }
    }
}
