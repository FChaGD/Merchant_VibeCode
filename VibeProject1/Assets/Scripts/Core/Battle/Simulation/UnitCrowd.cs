using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 하나의 전투 유닛 전원(양 진영)과 그 밀어내기·옆 돌기 계산(설계 161 §5). 전투마다 새로 만들고 BattleSimulationLoop가 등록·갱신한다 -
    /// 루프가 전투 중 추가되는 유닛까지 아는 유일한 곳이라 여기서 빠지는 유닛이 없다.
    /// 밀어내기만 하면 앞이 막힌 유닛이 뒤에 서 있고, 돌기만 하면 몰린 유닛이 겹친다 - 둘을 함께 쓴다.
    /// </summary>
    public sealed class UnitCrowd : IUnitCrowd
    {
        private sealed class Member
        {
            public IBattleCombatant Unit;
            public Vector2 LastPosition;
            public Vector2 Velocity;
            public float Speed;
        }

        // 격자의 반경 검사는 제곱거리라 아래 계산의 거리 비교와 반올림이 다를 수 있다 - 조금 넓게 찾고 정확한 판정은 각 계산이 한다.
        private const float SearchMargin = 0.01f;

        // 순서 = 격자의 유닛 번호.
        private readonly List<Member> members = new();
        private readonly Dictionary<IBattleCombatant, int> idsByUnit = new();
        private readonly UnitCrowdGrid grid = new();
        private float lastDeltaTime;

        public void Register(IBattleCombatant unit)
        {
            members.Add(new Member { Unit = unit, LastPosition = unit.Position });
            idsByUnit[unit] = grid.Add(unit.Position);
        }

        /// <summary>유닛 하나의 틱이 끝날 때마다 부른다 - 뒤 유닛이 옮겨 간 위치를 봐야 한다.</summary>
        public void UpdatePosition(IBattleCombatant unit) => grid.Move(idsByUnit[unit], unit.Position);

        /// <summary>유닛들이 움직이기 전에 부른다 - 직전 틱의 실제 이동(밀려난 것 포함)으로 속도를 잰다.</summary>
        public void BeginTick(float deltaTime)
        {
            for (var id = 0; id < members.Count; id++)
            {
                var member = members[id];
                if (!member.Unit.IsAlive)
                {
                    grid.Remove(id); // 죽거나 전장을 떠난 유닛은 돌아오지 않는다.
                    continue;
                }
                var position = member.Unit.Position;
                grid.Move(id, position);
                member.Velocity = lastDeltaTime > 0f ? (position - member.LastPosition) / lastDeltaTime : Vector2.zero;
                member.Speed = member.Velocity.magnitude;
                member.LastPosition = position;
            }
            lastDeltaTime = deltaTime;
        }

        public Vector2 ComputePushVelocity(IBattleCombatant self, Vector2 position)
        {
            var velocity = Vector2.zero;
            foreach (var id in grid.FindWithin(position, UnitCrowdTuning.PushRadius + SearchMargin))
            {
                var other = members[id].Unit;
                if (other == self || !other.IsAlive) continue;
                // 달아나는 상대가 교전 중인 유닛을 밀쳐 내지 않게 한다. 달아나는 쪽은 밀린다.
                if (other.IsFleeing && other.IsAlly != self.IsAlly) continue;

                var offset = position - other.Position;
                if (offset.sqrMagnitude >= UnitCrowdTuning.PushRadius * UnitCrowdTuning.PushRadius) continue;

                var distance = offset.magnitude;
                var direction = distance > 0.0001f ? offset / distance : Random.insideUnitCircle.normalized;
                velocity += direction * ((UnitCrowdTuning.PushRadius - distance) * UnitCrowdTuning.PushStrength);
            }
            return Vector2.ClampMagnitude(velocity, UnitCrowdTuning.MaxPushSpeed);
        }

        public Vector2 FindWaypoint(IBattleCombatant self, Vector2 position, Vector2 destination, IDamageable target, float deltaTime, ref UnitCrowdAvoidanceState state)
        {
            state.Blocker = null;
            var toDestination = destination - position;
            var destinationDistance = toDestination.magnitude;
            if (destinationDistance < 0.0001f) return destination;
            var forward = toDestination / destinationDistance;

            // 공격 대상에게 갈 때는 대상 자리에 서려는 것이 아니라 사거리에 들려는 것이라, 자리 차지·옆자리 규칙을 적용하지 않는다.
            var isSpot = target == null || (target.Position - destination).sqrMagnitude >= UnitCrowdTuning.PushRadius * UnitCrowdTuning.PushRadius;
            if (isSpot && destinationDistance <= UnitCrowdTuning.AvoidRadius && IsTaken(self, destination)) return position;

            if (!TryFindBlocker(self, position, destination, isSpot, target, out var blocker, out var toBlocker, out var blockerRadius, out var leftCrowd, out var rightCrowd))
            {
                state.ClearSeconds += deltaTime;
                if (state.ClearSeconds > UnitCrowdTuning.SideMemorySeconds)
                {
                    state.Side = 0;
                    state.BlockedSeconds = 0f;
                }
                return destination;
            }

            state.ClearSeconds = 0f;
            state.BlockedSeconds = isSpot && destinationDistance <= UnitCrowdTuning.UnreachableDistance ? state.BlockedSeconds + deltaTime : 0f;
            if (state.IsSpotUnreachable) return position;
            var isOpponent = blocker.Unit.IsAlly != self.IsAlly;
            if (isOpponent && !isSpot) state.Blocker = blocker.Unit;
            // 다가오는 상대와는 둘 다 자기 오른쪽으로 비켜야 엇갈린다. 이미 고른 쪽이 있어도 바꾼다 - 남겨 두면 같은 편으로 비켜 함께 옆으로 밀려간다(설계 163 §5.3).
            if (isOpponent && blocker.Speed > UnitCrowdTuning.MovingAllySpeed && Vector2.Dot(blocker.Velocity, toBlocker) < 0f) state.Side = -1;
            if (state.Side == 0) state.Side = ChooseSide(forward, toBlocker, leftCrowd, rightCrowd);
            var distance = toBlocker.magnitude;
            return position + ComputeAvoidDirection(toBlocker, distance, blockerRadius, forward, state.Side) * Mathf.Max(1f, distance);
        }

        public int GetOrder(IBattleCombatant self) => idsByUnit.TryGetValue(self, out var id) ? id : 0;

        public bool IsOccupied(IBattleCombatant self, Vector2 point)
        {
            foreach (var id in grid.FindWithin(point, UnitCrowdTuning.PushRadius + SearchMargin))
            {
                var member = members[id];
                if (member.Unit != self && member.Unit.IsAlive && (member.Unit.Position - point).sqrMagnitude < UnitCrowdTuning.PushRadius * UnitCrowdTuning.PushRadius) return true;
            }
            return false;
        }

        // 다른 유닛이 목적지에 서 있는지 - 밀어내기 때문에 들어설 수 없으므로 앞에서 멈춘다. 지나가는 중인 같은 편은 곧 비킨다.
        private bool IsTaken(IBattleCombatant self, Vector2 destination)
        {
            foreach (var id in grid.FindWithin(destination, UnitCrowdTuning.OccupiedRadius + SearchMargin))
            {
                var member = members[id];
                if (!IsObstacle(self, member)) continue;
                if ((member.Unit.Position - destination).sqrMagnitude < UnitCrowdTuning.OccupiedRadius * UnitCrowdTuning.OccupiedRadius) return true;
            }
            return false;
        }

        private static bool IsObstacle(IBattleCombatant self, Member member)
        {
            var other = member.Unit;
            if (other == self || !other.IsAlive || other.IsFleeing) return false;
            return other.IsAlly != self.IsAlly || member.Speed <= UnitCrowdTuning.MovingAllySpeed;
        }

        // 진행 방향 앞에서 길을 막는 가장 가까운 유닛. 좌우 혼잡도는 길을 막지 않는 옆 유닛까지 센다 - 돌아 들어갈 쪽이 붐비는지 보려고.
        private bool TryFindBlocker(IBattleCombatant self, Vector2 position, Vector2 destination, bool isSpot, IDamageable target,
            out Member blocker, out Vector2 toBlocker, out float blockerRadius, out float leftCrowd, out float rightCrowd)
        {
            var destinationDistance = (destination - position).magnitude;
            var forward = (destination - position) / destinationDistance;
            blocker = null;
            toBlocker = default;
            blockerRadius = UnitCrowdTuning.AvoidRadius;
            leftCrowd = rightCrowd = 0f;
            var nearest = float.MaxValue;
            foreach (var id in grid.FindWithin(position, UnitCrowdTuning.AvoidRadius + UnitCrowdTuning.LookAheadDistance + SearchMargin))
            {
                var member = members[id];
                var other = member.Unit;
                if (ReferenceEquals(other, target) || !IsObstacle(self, member)) continue;

                var offset = other.Position - position;
                var distance = offset.magnitude;
                if (distance > UnitCrowdTuning.AvoidRadius + UnitCrowdTuning.LookAheadDistance) continue;
                var along = Vector2.Dot(offset, forward);
                if (along <= 0f || along > destinationDistance) continue;

                var lateral = Lateral(forward, offset);
                if (lateral > 0f) leftCrowd += 1f / (UnitCrowdTuning.CrowdDistanceBias + distance);
                else rightCrowd += 1f / (UnitCrowdTuning.CrowdDistanceBias + distance);

                var radius = UnitCrowdTuning.AvoidRadius;
                if (isSpot)
                {
                    var fromDestination = (other.Position - destination).magnitude;
                    if (fromDestination < UnitCrowdTuning.OccupiedRadius) continue; // 자리를 차지한 유닛은 돌아가도 소용없다 - IsTaken이 앞에서 멈춘다.
                    if (fromDestination < UnitCrowdTuning.NeighborhoodRadius) radius = Mathf.Min(fromDestination, UnitCrowdTuning.PushRadius) - UnitCrowdTuning.NeighborClearanceMargin;
                }
                if (Mathf.Abs(lateral) >= radius || distance >= nearest) continue;
                nearest = distance;
                blocker = member;
                toBlocker = offset;
                blockerRadius = radius;
            }
            return nearest < float.MaxValue;
        }

        // 덜 붐비는 쪽. 비슷하면 막는 유닛의 중심이 치우친 반대쪽(덜 돌아가는 쪽).
        private static int ChooseSide(Vector2 forward, Vector2 toBlocker, float leftCrowd, float rightCrowd)
        {
            if (Mathf.Abs(leftCrowd - rightCrowd) > UnitCrowdTuning.CrowdTieThreshold) return leftCrowd > rightCrowd ? -1 : 1;
            return Lateral(forward, toBlocker) > 0f ? -1 : 1;
        }

        // 반경 밖이면 회피 원의 접선, 안이면 옆으로 미끄러지며 조금씩 바깥으로(BattleObstacleField와 같은 식, 설계 72 §4.3).
        private static Vector2 ComputeAvoidDirection(Vector2 toBlocker, float distance, float radius, Vector2 forward, int side)
        {
            var toCenter = distance > 0.0001f ? toBlocker / distance : forward;
            if (distance > radius) return Rotate(toCenter, side * Mathf.Asin(radius / distance));
            return (Rotate(toCenter, side * Mathf.PI * 0.5f) - toCenter * (1f - distance / radius)).normalized;
        }

        // 진행 방향 기준 왼쪽이면 양수.
        private static float Lateral(Vector2 forward, Vector2 offset) => forward.x * offset.y - forward.y * offset.x;

        private static Vector2 Rotate(Vector2 vector, float radians)
        {
            var cos = Mathf.Cos(radians);
            var sin = Mathf.Sin(radians);
            return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);
        }
    }
}
