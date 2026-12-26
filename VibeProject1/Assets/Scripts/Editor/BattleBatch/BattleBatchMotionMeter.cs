using System.Collections.Generic;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// 한 판의 움직임 품질(설계 161 §3). 겹침만 보면 유닛이 막혀 서 있거나 떨어서 줄인 것도 좋은 값으로 보이므로 막힘·떨림을 함께 잰다.
    /// 등장 때의 겹침을 빼려고 겹침·막힘은 첫 공격 뒤만 센다. 죽었거나 도주 중인 유닛은 뺀다.
    /// </summary>
    public sealed class BattleBatchMotionMeter
    {
        private const float StuckSpeed = 1f;
        private const float RangeMargin = 0.05f;
        // 이보다 짧은 이동은 방향이 뒤집혀도 떨림으로 보지 않는다(1/60초에 1cm = 초속 0.6m).
        private const float MinTremorSpeed = 0.6f;

        private readonly IReadOnlyList<IBattleCombatant> units;
        private readonly float tickSeconds;
        private readonly Vector2[] lastPositions;
        private readonly Vector2[] lastMoves;

        public int UnitTicks { get; private set; }
        public int OverlappedTicks { get; private set; }
        public int ApproachTicks { get; private set; }
        public int StuckTicks { get; private set; }
        public int MovingTicks { get; private set; }
        public int ReversedTicks { get; private set; }
        public float MaxSpeed { get; private set; }

        public BattleBatchMotionMeter(IReadOnlyList<IBattleCombatant> units, float tickSeconds)
        {
            this.units = units;
            this.tickSeconds = tickSeconds;
            lastPositions = new Vector2[units.Count];
            lastMoves = new Vector2[units.Count];
            for (var i = 0; i < units.Count; i++) lastPositions[i] = units[i].Position;
        }

        public void Sample(bool engaged)
        {
            for (var i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                var move = unit.Position - lastPositions[i];
                lastPositions[i] = unit.Position;
                if (!IsFighting(unit)) continue;

                var speed = move.magnitude / tickSeconds;
                MaxSpeed = Mathf.Max(MaxSpeed, speed);
                if (speed > MinTremorSpeed)
                {
                    MovingTicks++;
                    if (lastMoves[i].magnitude / tickSeconds > MinTremorSpeed && Vector2.Dot(move, lastMoves[i]) < 0f) ReversedTicks++;
                }
                lastMoves[i] = move;

                if (!engaged) continue;
                UnitTicks++;
                if (IsOverlapped(unit)) OverlappedTicks++;
                if (unit.IsHealer || unit.IsRanged || unit.CurrentTarget == null || Vector2.Distance(unit.CurrentTarget.Position, unit.Position) <= unit.Range + RangeMargin) continue;
                ApproachTicks++;
                if (speed < StuckSpeed) StuckTicks++;
            }
        }

        private bool IsOverlapped(IBattleCombatant unit)
        {
            foreach (var other in units)
            {
                if (other != unit && IsFighting(other) && (other.Position - unit.Position).sqrMagnitude < BattleBatchOverlapMeter.OverlapMeters * BattleBatchOverlapMeter.OverlapMeters) return true;
            }
            return false;
        }

        private static bool IsFighting(IBattleCombatant unit) => unit.IsAlive && !unit.IsFleeing;
    }
}
