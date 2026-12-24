using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 치유사 1기의 회복 대상·위치 판단(기획 156). BattleCharacterUnit은 공격 주기·사거리·이동 같은 공통 동작만 갖고, "누구를 회복하고 어디에 서는가"는
    /// 여기에 모은다 - 적을 노리는 기존 교전 경로를 건드리지 않기 위해서다.
    /// 회복 주기마다 대상을 다시 고른다. 공격처럼 대상이 죽을 때까지 고정하면 멀리 있는 한 명을 쫓는 동안 더 위급한 아군을 놓친다.
    /// </summary>
    public sealed class HealerTactics
    {
        // 재생·부동소수 오차로 만피 직전 값이 "다침"으로 남지 않게.
        private const float FullHpTolerance = 0.01f;
        // 경계에 딱 맞춰 서면 밀어내기로 조금만 밀려도 사거리를 벗어나므로 여유를 둔다.
        private const float ReachMargin = 0.25f;

        private readonly ITargetSelector selector;
        private readonly IHealerPositioning positioning;
        private readonly IUnitSpatialQuery spatialQuery;
        private readonly FrontlineFormationCoordinator clusters;
        private readonly List<IDamageable> buffer = new();
        private float reselectRemaining;
        // 활동 반경 이탈 판정 뒤 - 반경 안에서 닿는 아군만 회복한다. 회복 주기마다 다시 고르므로, 이 제한이 없으면 방금 포기한 먼 아군을 곧바로 다시 쫓는다.
        private bool confinedToZone;
        // 물러날 때 피하고 있는 적 - 적 사이에 끼면 가장 가까운 적이 매 틱 바뀌므로 기억해 둔다.
        private IDamageable retreatThreat;

        public IBattleCombatant Target { get; private set; }

        public HealerTactics(ITargetSelector selector, IHealerPositioning positioning, IUnitSpatialQuery spatialQuery, FrontlineFormationCoordinator clusters)
        {
            this.selector = selector;
            this.positioning = positioning;
            this.spatialQuery = spatialQuery;
            this.clusters = clusters;
        }

        /// <summary>치유사가 아닌 아군이 전장에 남아 있는지 - 없으면 치유사는 도주한다(기획 156 §3.5). 도주 중인 아군은 남은 것으로 보지 않는다.</summary>
        public static bool HasFighter(IReadOnlyList<IBattleCombatant> allies)
        {
            foreach (var ally in allies) if (IsPresent(ally) && !ally.IsHealer) return true;
            return false;
        }

        /// <returns>새 대상으로 바뀌었으면 true.</returns>
        public bool UpdateTarget(float deltaTime, IBattleCombatant self, IReadOnlyList<IBattleCombatant> allies, Vector2 homePosition, float range, float reselectInterval,
            IPursuitPolicy pursuit, IActivityRadiusZone zone)
        {
            reselectRemaining -= deltaTime;
            if (reselectRemaining > 0f && Target != null && IsPresent(Target) && IsHurt(Target)) return false;

            reselectRemaining = reselectInterval;
            var previous = Target;
            Select(self, allies, homePosition, range, pursuit, zone);
            if (Target == null && confinedToZone)
            {
                // 반경 안에 다친 아군이 없으면 제한을 푼다 - 다음에 다시 반경 밖까지 나갈 수 있다(공격 유닛의 이탈 뒤 재탐색과 같음).
                confinedToZone = false;
                Select(self, allies, homePosition, range, pursuit, zone);
            }
            return Target != null && !ReferenceEquals(Target, previous);
        }

        /// <summary>활동 반경 이탈 판정 - 반경 안에서 닿는 다친 아군으로 바꾼다(공격 유닛과 같은 규칙, 기획 12 §2.3).</summary>
        /// <returns>바꿀 대상이 있으면 true. 없으면 배치 위치로 돌아가야 한다.</returns>
        public bool TryRetargetWithinZone(IBattleCombatant self, IReadOnlyList<IBattleCombatant> allies, Vector2 homePosition, float range, IPursuitPolicy pursuit, IActivityRadiusZone zone)
        {
            confinedToZone = true;
            Select(self, allies, homePosition, range, pursuit, zone);
            if (Target == null) confinedToZone = false;
            return Target != null;
        }

        private void Select(IBattleCombatant self, IReadOnlyList<IBattleCombatant> allies, Vector2 homePosition, float range, IPursuitPolicy pursuit, IActivityRadiusZone zone)
        {
            buffer.Clear();
            foreach (var ally in allies)
            {
                if (ReferenceEquals(ally, self) || !IsPresent(ally) || !IsHurt(ally)) continue;
                if (!CanReach(ally.Position, range, pursuit, zone)) continue;
                if (positioning.CanTarget(homePosition, ally.Position, range)) buffer.Add(ally);
            }
            Target = buffer.Count > 0 ? selector.Select(self.Position, buffer) as IBattleCombatant : null;
        }

        // 추적 지침이 허용하는 자리에서 사거리가 닿는지 - 위치 고수는 반경 밖으로 못 나가므로, 닿지 않는 아군을 고르면 경계에 선 채 아무도 회복하지 못한다.
        private bool CanReach(Vector2 allyPosition, float range, IPursuitPolicy pursuit, IActivityRadiusZone zone)
        {
            var closest = confinedToZone ? zone.ClampToZone(allyPosition) : pursuit.ClampDestination(allyPosition, zone);
            var reach = range - ReachMargin;
            return (allyPosition - closest).sqrMagnitude <= reach * reach;
        }

        /// <param name="enemies">인식한 적 - 인식하지 않은 적은 등지지 않는다(사용자 결정, 2026-12-23).</param>
        public Vector2 ComputeMoveTarget(IBattleCombatant self, IReadOnlyList<IBattleCombatant> allies, IReadOnlyList<IDamageable> enemies, Vector2 homePosition, float range,
            IPursuitPolicy pursuit, IActivityRadiusZone zone)
        {
            var anchor = Target ?? FindNearestFighter(self, allies);
            var threat = anchor != null ? spatialQuery.FindNearest(anchor.Position, enemies) : null;
            var destination = positioning.ComputeMoveTarget(self.Position, Target, anchor, threat, range, homePosition);
            if (Target == null) return destination;
            // 등질 자리가 반경 밖이라 경계로 당겨지면 대상이 사거리를 벗어날 수 있다 - 그때는 자리보다 회복을 우선해 대상 쪽으로 붙는다.
            return (Target.Position - pursuit.ClampDestination(destination, zone)).magnitude > range ? Target.Position : destination;
        }

        /// <summary>
        /// 자기 보호로 물러날 자리 - 적의 정반대가 아니라 아군 군집의 뒤편이다(기획 156 §5). 정반대로만 물러나면 이동 속도가 같은 적과 전장
        /// 가장자리를 끝없이 돌아 전투가 끝나지 않는다. 군집은 방진 관리자의 계산을 같이 쓰고, 인원이 가장 많은 곳(같으면 가까운 곳)을 고른다.
        /// </summary>
        /// <returns>합류할 아군(치유사 제외)이 없으면 false.</returns>
        public bool TryGetRetreatDestination(IBattleCombatant self, IReadOnlyList<IBattleCombatant> allies, IDamageable nearestEnemy, float range, out Vector2 destination)
        {
            destination = default;
            CollectFighters(allies);
            if (buffer.Count == 0) return false;

            var threat = SelectRetreatThreat(self.Position, nearestEnemy);

            var center = Vector2.zero;
            var bestCount = 0;
            foreach (var cluster in clusters.ClusterByDistance(buffer))
            {
                var candidate = DamageableCollectionUtils.ComputeAveragePosition(cluster);
                if (cluster.Count < bestCount) continue;
                if (cluster.Count == bestCount && (candidate - self.Position).sqrMagnitude >= (center - self.Position).sqrMagnitude) continue;
                center = candidate;
                bestCount = cluster.Count;
            }

            var behind = center - threat.Position;
            destination = behind.sqrMagnitude > 0.0001f ? center + behind.normalized * (range * TacticsTuning.HealerRearRangeRatio) : center;
            destination = DetourAround(self.Position, destination, threat.Position, range * TacticsTuning.KitingProximityRangeRatio);
            return true;
        }

        // 다른 적이 확실히 더 가까워졌을 때만 피할 적을 바꾼다 - 매번 가장 가까운 적을 쓰면 비켜 가는 방향이 틱마다 뒤집혀 제자리에서 떤다.
        private IDamageable SelectRetreatThreat(Vector2 selfPosition, IDamageable nearestEnemy)
        {
            var keep = retreatThreat is { IsAlive: true }
                && (retreatThreat.Position - selfPosition).magnitude <= (nearestEnemy.Position - selfPosition).magnitude + TacticsTuning.HealerThreatSwitchMarginMeters;
            if (!keep) retreatThreat = nearestEnemy;
            return retreatThreat;
        }

        // 군집이 적 너머에 있으면 곧장 갈 때 적과 부딪힌다 - 가는 길이 적에게 clearance보다 가까워지면 군집 쪽으로 도는 옆 방향으로 비켜 간다.
        private static Vector2 DetourAround(Vector2 from, Vector2 to, Vector2 threat, float clearance)
        {
            var path = to - from;
            var toThreat = threat - from;
            var along = Vector2.Dot(path, toThreat);
            if (along <= 0f || along >= path.sqrMagnitude) return to; // 적이 뒤에 있거나 도착지보다 멀다

            var side = path.x * toThreat.y - path.y * toThreat.x;
            if (Mathf.Abs(side) >= clearance * path.magnitude) return to;

            var sideways = side > 0f ? new Vector2(toThreat.y, -toThreat.x) : new Vector2(-toThreat.y, toThreat.x);
            return sideways.sqrMagnitude > 0.0001f ? from + sideways.normalized * clearance : to;
        }

        private IDamageable FindNearestFighter(IBattleCombatant self, IReadOnlyList<IBattleCombatant> allies)
        {
            CollectFighters(allies);
            return spatialQuery.FindNearest(self.Position, buffer);
        }

        private void CollectFighters(IReadOnlyList<IBattleCombatant> allies)
        {
            buffer.Clear();
            foreach (var ally in allies) if (IsPresent(ally) && !ally.IsHealer) buffer.Add(ally);
        }

        private static bool IsPresent(IBattleCombatant unit) => unit.IsAlive && !unit.IsFleeing;
        private static bool IsHurt(IBattleCombatant unit) => unit.CurrentHp < unit.MaxHp - FullHpTolerance;
    }

    /// <summary>
    /// 역할군 방향성 지시 Id → 치유사 판단 조립. 유닛이 아군을 회복하는지는 고른 우선순위가 정한다 - 지원가 역할군에 공격 겸·강화 직업이 더해져도
    /// (기획 156 §2) 역할군 Id로 갈라 놓지 않아 그대로 확장된다.
    /// </summary>
    public static class HealerTacticsFactory
    {
        public static bool IsHealPriority(string targetPriority) => targetPriority is "LowestHpRatioAlly" or "NearestAlly" or "FrontlineAllyFirst" or "RangedAllyFirst";

        public static HealerTactics Create(string targetPriority, string positioning, IUnitSpatialQuery spatialQuery, FrontlineFormationCoordinator clusters)
            => new(CreateSelector(targetPriority, spatialQuery), CreatePositioning(positioning), spatialQuery, clusters);

        private static ITargetSelector CreateSelector(string targetPriority, IUnitSpatialQuery spatialQuery) => targetPriority switch
        {
            "LowestHpRatioAlly" => new LowestHpRatioAllyTargetSelector(),
            "NearestAlly" => new NearestTargetSelector(spatialQuery),
            "FrontlineAllyFirst" => new LowestHpRatioAllyTargetSelector("Frontline"),
            "RangedAllyFirst" => new LowestHpRatioAllyTargetSelector("RangedDealer"),
            _ => throw new ArgumentOutOfRangeException(nameof(targetPriority), targetPriority, null),
        };

        private static IHealerPositioning CreatePositioning(string positioning) => positioning switch
        {
            "KeepRear" => new KeepRearHealerPositioning(),
            "ApproachHeal" => new ApproachHealerPositioning(),
            "Stationary" => new StationaryHealerPositioning(),
            _ => throw new ArgumentOutOfRangeException(nameof(positioning), positioning, null),
        };
    }
}
