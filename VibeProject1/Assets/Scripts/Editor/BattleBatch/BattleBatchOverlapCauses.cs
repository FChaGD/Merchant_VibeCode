using System.Collections.Generic;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>한 원인으로 생긴 겹침의 합계.</summary>
    public sealed class BattleBatchOverlapCause
    {
        public int Count;
        public int Ticks;
        /// <summary>겹친 채 둘 다 스스로 움직이지 않은 틱(공격 중이거나 사거리 안이라 멈춤).</summary>
        public int StillTicks;
    }

    /// <summary>
    /// 겹침이 생긴 순간 두 유닛을 가깝게 만든 이동이 무엇이었는지 가른다(설계 160 §13). 등장 때 한 점에서 출발한 겹침은 빼려고, 한 번이라도 떨어진 뒤
    /// 다시 겹친 쌍만 센다. 마지막 한 틱만 보면 우연히 큰 값이 원인이 되므로, 약 0.3초 동안 가까워진 양을 이동 종류별로 쌓아 가장 큰 것을 원인으로 본다.
    /// </summary>
    public sealed class BattleBatchOverlapCauses
    {
        // 1/60초 틱에서 시정수 약 0.33초.
        private const float MemoryPerTick = 0.95f;
        private const float StillMeters = 0.0005f;

        private struct Pair
        {
            public bool Separated;
            public float MoveA, MoveB, Push, Obstacle;
            public BattleBatchOverlapCause Current;
        }

        private readonly IReadOnlyList<IBattleCombatant> units;
        private readonly BattleBatchMotionProbe probe;
        private readonly float tickSeconds;
        private readonly Pair[,] pairs;
        private readonly Vector2[] before;
        private readonly Vector2[] move;
        private readonly Vector2[] push;
        private readonly Vector2[] obstacle;

        public Dictionary<(BattleBatchPairKind Kind, string Cause), BattleBatchOverlapCause> Causes { get; } = new();

        public BattleBatchOverlapCauses(IReadOnlyList<IBattleCombatant> units, BattleBatchMotionProbe probe, float tickSeconds)
        {
            this.units = units;
            this.probe = probe;
            this.tickSeconds = tickSeconds;
            pairs = new Pair[units.Count, units.Count];
            before = new Vector2[units.Count];
            move = new Vector2[units.Count];
            push = new Vector2[units.Count];
            obstacle = new Vector2[units.Count];
            for (var i = 0; i < units.Count; i++) before[i] = units[i].Position;
        }

        /// <summary>전투가 한 틱 진행된 뒤 부른다.</summary>
        public void Sample()
        {
            for (var i = 0; i < units.Count; i++)
            {
                if (!probe.TryGetStep(units[i], out var moved, out var pushVelocity)) moved = before[i];
                move[i] = moved - before[i];
                push[i] = pushVelocity * tickSeconds;
                obstacle[i] = units[i].Position - moved - push[i];
            }

            for (var i = 0; i < units.Count; i++)
                for (var j = i + 1; j < units.Count; j++) SamplePair(i, j);

            for (var i = 0; i < units.Count; i++) before[i] = units[i].Position;
        }

        private void SamplePair(int i, int j)
        {
            ref var pair = ref pairs[i, j];
            if (!IsFighting(units[i]) || !IsFighting(units[j]))
            {
                pair = default;
                return;
            }

            var toJ = (before[j] - before[i]).normalized;
            pair.MoveA = pair.MoveA * MemoryPerTick + Vector2.Dot(move[i], toJ);
            pair.MoveB = pair.MoveB * MemoryPerTick - Vector2.Dot(move[j], toJ);
            pair.Push = pair.Push * MemoryPerTick + Vector2.Dot(push[i] - push[j], toJ);
            pair.Obstacle = pair.Obstacle * MemoryPerTick + Vector2.Dot(obstacle[i] - obstacle[j], toJ);

            if (Vector2.Distance(units[i].Position, units[j].Position) >= BattleBatchOverlapMeter.OverlapMeters)
            {
                pair.Separated = true;
                pair.Current = null;
                return;
            }
            if (!pair.Separated) return;

            if (pair.Current == null)
            {
                pair.Current = Find(units[i], units[j], pair);
                pair.Current.Count++;
            }
            pair.Current.Ticks++;
            if (move[i].magnitude < StillMeters && move[j].magnitude < StillMeters) pair.Current.StillTicks++;
        }

        private static bool IsFighting(IBattleCombatant unit) => unit.IsAlive && !unit.IsFleeing;

        private BattleBatchOverlapCause Find(IBattleCombatant a, IBattleCombatant b, Pair pair)
        {
            var kind = a.IsAlly != b.IsAlly ? BattleBatchPairKind.Opponents : a.IsAlly ? BattleBatchPairKind.Allies : BattleBatchPairKind.Enemies;
            var byMove = Mathf.Max(pair.MoveA, pair.MoveB);
            var cause = pair.Push > byMove && pair.Push >= pair.Obstacle ? "유닛끼리 밀어냄"
                : pair.Obstacle > byMove ? "마차·시설이 밀어냄"
                : pair.MoveA >= pair.MoveB ? DescribeMove(a, b) : DescribeMove(b, a);
            if (!Causes.TryGetValue((kind, cause), out var found)) Causes.Add((kind, cause), found = new BattleBatchOverlapCause());
            return found;
        }

        private static string DescribeMove(IBattleCombatant mover, IBattleCombatant other)
        {
            var who = !mover.IsAlly ? "적" : mover.IsHealer ? "치유사" : mover.IsRanged ? "궁수" : "전열";
            var target = mover.CurrentTarget;
            var why = target == null ? "대상 없이 이동"
                : target == other ? "겹친 상대가 자기 대상"
                : mover.IsAlly == other.IsAlly && target == other.CurrentTarget ? "같은 대상으로 이동"
                : "다른 대상으로 이동";
            return $"{who} 이동 - {why}";
        }
    }
}
