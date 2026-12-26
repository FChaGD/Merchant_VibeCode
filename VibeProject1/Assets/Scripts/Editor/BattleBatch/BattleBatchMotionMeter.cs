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

        // 비비기(설계 163 §7) - 이 시간 동안 이만큼 움직였는데 대상 쪽으로는 거의 못 간 구간.
        private const float JostleWindowSeconds = 0.5f;
        private const float JostleMinTravel = 0.3f;
        private const float JostleMaxProgress = 0.1f;
        // 구간의 절반 이상 대상이 아닌 상대편이 이 안에 있었으면 상대편과 비빈 것으로 본다. 나머지는 자리가 없어 같은 편 바깥을 도는 이동이다.
        private const float JostleContactMeters = 1.5f;

        private struct ApproachWindow
        {
            public IDamageable Target;
            // 구간을 시작할 때의 대상 위치 - 달아나는 대상을 쫓는 이동을 비비기로 세지 않는다.
            public Vector2 TargetPosition;
            public float StartDistance;
            public float Travelled;
            public int Ticks;
            public int ContactTicks;
        }

        private readonly IReadOnlyList<IBattleCombatant> units;
        private readonly float tickSeconds;
        private readonly Vector2[] lastPositions;
        private readonly Vector2[] lastMoves;
        private readonly ApproachWindow[] windows;

        public int UnitTicks { get; private set; }
        public int OverlappedTicks { get; private set; }
        public int ApproachTicks { get; private set; }
        public int StuckTicks { get; private set; }
        public int JostleTicks { get; private set; }
        public int OpponentJostleTicks { get; private set; }
        /// <summary>대상은 사거리 밖인데 다른 적이 사거리 안에 있던 틱.</summary>
        public int IgnoredTicks { get; private set; }
        public int MovingTicks { get; private set; }
        public int ReversedTicks { get; private set; }
        public float MaxSpeed { get; private set; }

        public BattleBatchMotionMeter(IReadOnlyList<IBattleCombatant> units, float tickSeconds)
        {
            this.units = units;
            this.tickSeconds = tickSeconds;
            lastPositions = new Vector2[units.Count];
            lastMoves = new Vector2[units.Count];
            windows = new ApproachWindow[units.Count];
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
                if (unit.IsHealer || unit.IsRanged || unit.CurrentTarget == null || Vector2.Distance(unit.CurrentTarget.Position, unit.Position) <= unit.Range + RangeMargin)
                {
                    windows[i] = default;
                    continue;
                }
                ApproachTicks++;
                if (speed < StuckSpeed) StuckTicks++;
                if (HasOtherOpponentWithin(unit, unit.Range)) IgnoredTicks++;
                SampleJostle(ref windows[i], unit, move.magnitude);
            }
        }

        private void SampleJostle(ref ApproachWindow window, IBattleCombatant unit, float travelled)
        {
            if (window.Target != unit.CurrentTarget)
            {
                window = new ApproachWindow { Target = unit.CurrentTarget, TargetPosition = unit.CurrentTarget.Position, StartDistance = Vector2.Distance(unit.CurrentTarget.Position, unit.Position) };
                return;
            }
            window.Travelled += travelled;
            window.Ticks++;
            if (HasOtherOpponentWithin(unit, JostleContactMeters)) window.ContactTicks++;
            if (window.Ticks * tickSeconds < JostleWindowSeconds) return;
            var progress = window.StartDistance - Vector2.Distance(window.TargetPosition, unit.Position);
            if (window.Travelled >= JostleMinTravel && progress < JostleMaxProgress)
            {
                JostleTicks += window.Ticks;
                if (window.ContactTicks * 2 >= window.Ticks) OpponentJostleTicks += window.Ticks;
            }
            window = default;
        }

        private bool HasOtherOpponentWithin(IBattleCombatant unit, float distance)
        {
            foreach (var other in units)
            {
                if (other.IsAlly != unit.IsAlly && !ReferenceEquals(other, unit.CurrentTarget) && IsFighting(other) && Vector2.Distance(other.Position, unit.Position) <= distance) return true;
            }
            return false;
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
