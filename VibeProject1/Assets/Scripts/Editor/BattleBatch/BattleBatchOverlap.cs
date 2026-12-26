using System.Collections.Generic;
using UnityEngine;

namespace Game.Core.Editor
{
    public enum BattleBatchPairKind { Allies, Enemies, Opponents }

    /// <summary>한 판, 한 구분(아군끼리·적끼리·적과 아군), 한 구간의 겹침 집계.</summary>
    public sealed class BattleBatchOverlapStat
    {
        public int UnitTicks;
        public int OverlappedUnitTicks;
        public int DeepUnitTicks;
        public int PeakPairs;
        public float PeakSeconds;
        public float LongestSeconds;
        public float MinDistance = float.PositiveInfinity;
    }

    /// <summary>
    /// 유닛 중심 간 거리로 겹침을 잰다(설계 160 §12). 등장 직후는 모든 적이 같은 좌표에서 출발해 반드시 겹치므로, 첫 공격 전과 후를 나눠 집계한다.
    /// 전투 유닛이 아니라 위치만 받는다 - 죽었거나 도주 중인 유닛은 null로 넘겨 뺀다.
    /// </summary>
    public sealed class BattleBatchOverlapMeter
    {
        // 그림 높이 1m의 절반. 이보다 가까우면 겹친 것으로 센다.
        public const float OverlapMeters = 0.5f;
        // 거의 한 유닛으로 보이는 거리.
        public const float DeepMeters = 0.25f;
        private const int KindCount = 3;

        private readonly float tickSeconds;
        private readonly BattleBatchOverlapStat[] stats = new BattleBatchOverlapStat[KindCount * 2];
        // 쌍마다 겹침이 이어진 틱 수. 유닛 수는 전투 중 바뀌지 않는다(증원 제외).
        private readonly int[,] streaks;
        private readonly float[,] nearest;
        private bool wasEngaged;

        public BattleBatchOverlapMeter(int unitCount, float tickSeconds)
        {
            this.tickSeconds = tickSeconds;
            streaks = new int[unitCount, unitCount];
            nearest = new float[KindCount, unitCount];
            for (var i = 0; i < stats.Length; i++) stats[i] = new BattleBatchOverlapStat();
        }

        public BattleBatchOverlapStat Get(BattleBatchPairKind kind, bool engaged) => stats[(int)kind + (engaged ? KindCount : 0)];

        /// <summary>한 틱의 위치를 더한다. positions는 아군 다음에 적이 오며 순서가 매번 같아야 한다.</summary>
        public void Sample(IReadOnlyList<Vector2?> positions, int allyCount, bool engaged, float seconds)
        {
            // 등장 때부터 이어진 겹침을 교전 중 지속 시간에 넣지 않는다.
            if (engaged && !wasEngaged) System.Array.Clear(streaks, 0, streaks.Length);
            wasEngaged = engaged;

            for (var kind = 0; kind < KindCount; kind++)
                for (var i = 0; i < positions.Count; i++) nearest[kind, i] = float.PositiveInfinity;

            var pairs = new int[KindCount];
            for (var i = 0; i < positions.Count; i++)
            {
                for (var j = i + 1; j < positions.Count; j++)
                {
                    if (positions[i] == null || positions[j] == null)
                    {
                        streaks[i, j] = 0;
                        continue;
                    }

                    var kind = j < allyCount ? BattleBatchPairKind.Allies : i >= allyCount ? BattleBatchPairKind.Enemies : BattleBatchPairKind.Opponents;
                    var distance = Vector2.Distance(positions[i].Value, positions[j].Value);
                    nearest[(int)kind, i] = Mathf.Min(nearest[(int)kind, i], distance);
                    nearest[(int)kind, j] = Mathf.Min(nearest[(int)kind, j], distance);
                    if (distance >= OverlapMeters)
                    {
                        streaks[i, j] = 0;
                        continue;
                    }

                    pairs[(int)kind]++;
                    var stat = Get(kind, engaged);
                    stat.LongestSeconds = Mathf.Max(stat.LongestSeconds, ++streaks[i, j] * tickSeconds);
                }
            }

            for (var kind = 0; kind < KindCount; kind++)
            {
                var stat = Get((BattleBatchPairKind)kind, engaged);
                if (pairs[kind] > stat.PeakPairs)
                {
                    stat.PeakPairs = pairs[kind];
                    stat.PeakSeconds = seconds;
                }
                for (var i = 0; i < positions.Count; i++)
                {
                    // 비교할 상대가 없는 유닛(혼자 남은 아군 등)은 비율의 분모에서 뺀다.
                    var distance = nearest[kind, i];
                    if (float.IsPositiveInfinity(distance)) continue;
                    stat.UnitTicks++;
                    if (distance < OverlapMeters) stat.OverlappedUnitTicks++;
                    if (distance < DeepMeters) stat.DeepUnitTicks++;
                    stat.MinDistance = Mathf.Min(stat.MinDistance, distance);
                }
            }
        }
    }
}
