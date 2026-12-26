using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// 유닛마다 "스스로 이동한 뒤 위치"와 "밀려나는 속도"를 읽는다(설계 160 §13). 유닛은 이동 → 밀어내기 → 장애물 빼내기 순서로 위치를 바꾸고
    /// 밀어내기만 IUnitCrowd를 거치므로, 전투마다 그 참조를 감싸면 게임 코드를 고치지 않고 셋을 나눌 수 있다. 결과값은 바꾸지 않는다.
    /// </summary>
    public sealed class BattleBatchMotionProbe
    {
        private readonly Dictionary<IBattleCombatant, (Vector2 Moved, Vector2 PushVelocity)> steps = new();

        public void BeginBattle(IReadOnlyList<IBattleCombatant> units)
        {
            steps.Clear();
            var field = typeof(BattleCharacterUnit).GetField("crowd", BindingFlags.NonPublic | BindingFlags.Instance)
                ?? throw new InvalidOperationException($"{nameof(BattleCharacterUnit)}의 'crowd'를 찾지 못했다 - 이름이 바뀌었으면 {nameof(BattleBatchMotionProbe)}도 고친다.");
            foreach (var unit in units) field.SetValue(unit, new Recorder((IUnitCrowd)field.GetValue(unit), steps));
        }

        public bool TryGetStep(IBattleCombatant unit, out Vector2 moved, out Vector2 pushVelocity)
        {
            var found = steps.TryGetValue(unit, out var step);
            (moved, pushVelocity) = step;
            return found;
        }

        private sealed class Recorder : IUnitCrowd
        {
            private readonly IUnitCrowd inner;
            private readonly Dictionary<IBattleCombatant, (Vector2, Vector2)> steps;

            public Recorder(IUnitCrowd inner, Dictionary<IBattleCombatant, (Vector2, Vector2)> steps)
            {
                this.inner = inner;
                this.steps = steps;
            }

            public Vector2 ComputePushVelocity(IBattleCombatant self, Vector2 position)
            {
                var velocity = inner.ComputePushVelocity(self, position);
                steps[self] = (position, velocity);
                return velocity;
            }

            public Vector2 FindWaypoint(IBattleCombatant self, Vector2 position, Vector2 destination, IDamageable target, float deltaTime, ref UnitCrowdAvoidanceState state) =>
                inner.FindWaypoint(self, position, destination, target, deltaTime, ref state);

            public int GetOrder(IBattleCombatant self) => inner.GetOrder(self);

            public bool IsOccupied(IBattleCombatant self, Vector2 point) => inner.IsOccupied(self, point);
        }
    }
}
