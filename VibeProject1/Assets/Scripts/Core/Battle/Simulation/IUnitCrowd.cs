using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 유닛이 주변 전투 유닛(양 진영)과 겹치지 않게 하는 계약(설계 161 §4). 유닛은 목록을 몰라도 된다. Tick의 대상 목록으로 대신하지 않는 이유:
    /// 적이 받는 목록에는 마차·시설·잔해가 섞여 있고, 그쪽은 IObstacleNavigator가 따로 처리한다.
    /// </summary>
    public interface IUnitCrowd
    {
        /// <summary>주변 유닛에 밀려나는 속도(초속 m). 밀 유닛이 없으면 0.</summary>
        Vector2 ComputePushVelocity(IBattleCombatant self, Vector2 position);

        /// <summary>
        /// 가는 길을 다른 유닛이 막으면 비켜 갈 임시 목적지, 가려는 자리에 다른 유닛이 서 있고 그 앞까지 왔으면 position(멈춤), 아니면 destination 그대로. target(공격 대상)은 피하지 않는다.
        /// 마차·시설 조향보다 먼저 부르고 결과를 그쪽 목적지로 넘긴다.
        /// </summary>
        Vector2 FindWaypoint(IBattleCombatant self, Vector2 position, Vector2 destination, IDamageable target, float deltaTime, ref UnitCrowdAvoidanceState state);

        /// <summary>전투 안에서의 유닛 순번. 유닛마다 계산 시점을 나눌 때 쓴다.</summary>
        int GetOrder(IBattleCombatant self);

        /// <summary>다른 유닛이 이 자리를 차지해 밀어내기 때문에 들어설 수 없는지.</summary>
        bool IsOccupied(IBattleCombatant self, Vector2 point);
    }

    /// <summary>유닛 한 명이 도는 쪽. 기본값 = 정하지 않음.</summary>
    public struct UnitCrowdAvoidanceState
    {
        // +1 = 왼쪽으로 돎, -1 = 오른쪽, 0 = 정하지 않음(ObstacleAvoidanceState.Side와 같은 부호).
        public int Side;
        public float ClearSeconds;
        // 자리 가까이에서 막혀 있던 시간.
        public float BlockedSeconds;
        // 공격하러 가는 길을 막은 상대편. 없거나 같은 편이 막았거나 대열 자리로 가는 길이면 null. 유닛이 공격 대상을 바꿀지 정할 때 읽는다(설계 163).
        public IBattleCombatant Blocker;
        /// <summary>둘러싸여 들어갈 수 없는 자리라 멈춰 있는지. 길이 트이거나 자리가 멀어지면 풀린다.</summary>
        public readonly bool IsSpotUnreachable => BlockedSeconds > UnitCrowdTuning.UnreachableSeconds;
    }

    /// <summary>주변 유닛이 없는 경우(미리보기 유닛, 유닛 하나만 보는 테스트).</summary>
    public sealed class NullUnitCrowd : IUnitCrowd
    {
        public static readonly NullUnitCrowd Instance = new();

        private NullUnitCrowd() { }

        public Vector2 ComputePushVelocity(IBattleCombatant self, Vector2 position) => Vector2.zero;
        public Vector2 FindWaypoint(IBattleCombatant self, Vector2 position, Vector2 destination, IDamageable target, float deltaTime, ref UnitCrowdAvoidanceState state) => destination;
        public int GetOrder(IBattleCombatant self) => 0;
        public bool IsOccupied(IBattleCombatant self, Vector2 point) => false;
    }
}
