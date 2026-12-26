using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Game.Core.Editor
{
    /// <summary>기록을 결과 문서로 정리한다(설계 160 §5). 조건끼리 비교하는 표를 맨 위에 두고, 이상한 판을 다시 돌릴 수 있게 난수값을 적는다.</summary>
    public static class BattleBatchReport
    {
        private const int MaxSeeds = 5;

        public static string Build(IReadOnlyList<BattleBatchScenarioResult> results, double elapsedSeconds)
        {
            var text = new StringBuilder("# 전투 반복 실행 결과\n\n");
            text.Append($"계산 시간 {elapsedSeconds:F1}초. 전투 시간·사망·도주·파괴는 한 판 평균이다. 미결은 300초 안에 끝나지 않은 판이다.\n\n");
            text.Append("| 조건 | 판수 | 승률 | 패배 | 미결 | 전투 시간(최소~최대) | 사망 | 도주 | 마차 파괴 | 시설 파괴 | 적 도주 |\n|---|---|---|---|---|---|---|---|---|---|---|\n");
            foreach (var result in results) AppendSummaryRow(text, result.Name, result.Records);
            text.Append($"\n움직임(첫 공격 뒤). 겹침 = 누구와든 중심 간 {BattleBatchOverlapMeter.OverlapMeters}m 미만인 유닛·시간, 막힘 = 근접 유닛이 사거리 밖 대상에게 가는 중 거의 못 움직인 시간, 비비기 = 그 유닛이 움직이는데도 대상 쪽으로 가지 못한 시간(상대편 = 대상이 아닌 적과 붙어서, 나머지는 자리가 없어 같은 편 바깥을 도는 시간), 옆의 적 무시 = 그 유닛의 사거리 안에 다른 적이 있던 시간, 떨림 = 이동 방향이 뒤집힌 틱(전 구간).\n\n")
                .Append("| 조건 | 전체 겹침 | 막힘 | 비비기(상대편) | 옆의 적 무시 | 떨림 | 최고 속도 |\n|---|---|---|---|---|---|---|\n");
            foreach (var result in results)
            {
                var motions = result.Records.Select(r => r.Motion).ToList();
                text.Append($"| {result.Name} | {Percent(motions.Sum(m => m.OverlappedTicks), motions.Sum(m => m.UnitTicks))} | {Percent(motions.Sum(m => m.StuckTicks), motions.Sum(m => m.ApproachTicks))}")
                    .Append($" | {Percent(motions.Sum(m => m.JostleTicks), motions.Sum(m => m.ApproachTicks))}({Percent(motions.Sum(m => m.OpponentJostleTicks), motions.Sum(m => m.ApproachTicks))}) | {Percent(motions.Sum(m => m.IgnoredTicks), motions.Sum(m => m.ApproachTicks))}")
                    .Append($" | {Percent(motions.Sum(m => m.ReversedTicks), motions.Sum(m => m.MovingTicks))} | 초속 {motions.Max(m => m.MaxSpeed):F1}m |\n");
            }
            foreach (var result in results) AppendDetail(text, result);
            return text.ToString();
        }

        private static void AppendSummaryRow(StringBuilder text, string name, IReadOnlyCollection<BattleBatchRecord> records)
        {
            text.Append($"| {name} | {records.Count} | {Rate(records, BattleBatchOutcome.Victory)} | {Count(records, BattleBatchOutcome.Defeat)} | {Count(records, BattleBatchOutcome.Unfinished)}")
                .Append($" | {records.Average(r => r.Seconds):F1}초({records.Min(r => r.Seconds):F1}~{records.Max(r => r.Seconds):F1})")
                .Append($" | {records.Average(r => r.Died.Count(d => d)):F2} | {records.Average(r => r.Fled.Count(f => f)):F2}")
                .Append($" | {records.Average(r => r.WagonsDestroyed):F2} | {records.Average(r => r.FacilitiesDestroyed):F2} | {records.Average(r => r.EnemiesFled):F2} |\n");
        }

        private static void AppendDetail(StringBuilder text, BattleBatchScenarioResult result)
        {
            var records = result.Records;
            text.Append($"\n## {result.Name}\n\n{result.Settings}\n\n");

            text.Append("| 적 | 판수 | 승률 | 전투 시간 | 사망 | 도주 |\n|---|---|---|---|---|---|\n");
            foreach (var group in records.GroupBy(r => (r.EnemyType, r.EnemyCount)).OrderBy(g => g.Key.EnemyType).ThenBy(g => g.Key.EnemyCount))
            {
                text.Append($"| {group.Key.EnemyType} {group.Key.EnemyCount} | {group.Count()} | {Rate(group.ToList(), BattleBatchOutcome.Victory)} | {group.Average(r => r.Seconds):F1}초")
                    .Append($" | {group.Average(r => r.Died.Count(d => d)):F2} | {group.Average(r => r.Fled.Count(f => f)):F2} |\n");
            }

            text.Append("\n| 캐릭터 | 사망률 | 도주율 | 남은 HP 평균 |\n|---|---|---|---|\n");
            for (var i = 0; i < result.Characters.Count; i++)
            {
                var index = i;
                text.Append($"| {result.Characters[i]} | {Percent(records.Count(r => r.Died[index]), records.Count)} | {Percent(records.Count(r => r.Fled[index]), records.Count)}")
                    .Append($" | {records.Average(r => r.HpRatio[index]) * 100f:F0}% |\n");
            }

            AppendOverlap(text, records);
            AppendOverlapCauses(text, records);

            text.Append('\n');
            foreach (var cause in records.Where(r => r.Outcome == BattleBatchOutcome.Defeat).GroupBy(r => r.DefeatCause))
                text.Append($"- 패배 원인 {cause.Key}: {cause.Count()}판\n");
            AppendSeeds(text, "패배한 판", records.Where(r => r.Outcome == BattleBatchOutcome.Defeat));
            AppendSeeds(text, "미결인 판", records.Where(r => r.Outcome == BattleBatchOutcome.Unfinished));
            AppendSeeds(text, "가장 긴 판", records.OrderByDescending(r => r.Seconds).Take(1));
        }

        private static void AppendOverlap(StringBuilder text, IReadOnlyCollection<BattleBatchRecord> records)
        {
            text.Append($"\n겹침: 중심 간 거리 {BattleBatchOverlapMeter.OverlapMeters}m 미만(심함 {BattleBatchOverlapMeter.DeepMeters}m 미만). 비율은 겹친 상대가 있던 유닛·시간의 비율이고 도주 중인 유닛은 뺀다.\n\n")
                .Append("| 구분 | 구간 | 겹침 비율 | 심한 겹침 비율 | 동시 겹침 쌍 최대(평균/최악) | 한 쌍 최장 지속(평균/최악) | 최소 거리 | 최악 판 |\n|---|---|---|---|---|---|---|---|\n");
            foreach (var engaged in new[] { false, true })
            {
                foreach (var (kind, label) in new[] { (BattleBatchPairKind.Allies, "아군끼리"), (BattleBatchPairKind.Enemies, "적끼리"), (BattleBatchPairKind.Opponents, "적과 아군") })
                {
                    var stats = records.Select(r => (r.Seed, Stat: r.Overlap.Get(kind, engaged))).Where(s => s.Stat.UnitTicks > 0).ToList();
                    if (stats.Count == 0) continue;
                    var total = stats.Sum(s => (long)s.Stat.UnitTicks);
                    var worst = stats.OrderByDescending(s => s.Stat.PeakPairs).First();
                    text.Append($"| {label} | {(engaged ? "교전 중" : "첫 공격 전")} | {100.0 * stats.Sum(s => (long)s.Stat.OverlappedUnitTicks) / total:F1}% | {100.0 * stats.Sum(s => (long)s.Stat.DeepUnitTicks) / total:F1}%")
                        .Append($" | {stats.Average(s => s.Stat.PeakPairs):F1} / {worst.Stat.PeakPairs} | {stats.Average(s => s.Stat.LongestSeconds):F1}초 / {stats.Max(s => s.Stat.LongestSeconds):F1}초")
                        .Append($" | {stats.Min(s => s.Stat.MinDistance):F2}m | {(worst.Stat.PeakPairs > 0 ? $"seed {worst.Seed}, {worst.Stat.PeakSeconds:F1}초" : "-")} |\n");
                }
            }
        }

        private static void AppendOverlapCauses(StringBuilder text, IReadOnlyCollection<BattleBatchRecord> records)
        {
            text.Append("\n겹침 원인: 한 번 떨어졌다가 다시 겹친 쌍만 센다(등장 때의 겹침 제외). 시간 비중은 같은 구분 안에서의 비중이다.\n\n")
                .Append("| 구분 | 원인 | 판당 횟수 | 판당 겹친 시간 | 시간 비중 | 1회 평균 지속 | 둘 다 멈춰 있던 비율 |\n|---|---|---|---|---|---|---|\n");
            foreach (var (kind, label) in new[] { (BattleBatchPairKind.Opponents, "적과 아군"), (BattleBatchPairKind.Allies, "아군끼리"), (BattleBatchPairKind.Enemies, "적끼리") })
            {
                var causes = records.SelectMany(r => r.OverlapCauses.Causes).Where(c => c.Key.Kind == kind).GroupBy(c => c.Key.Cause)
                    .Select(g => (Name: g.Key, Count: g.Sum(c => c.Value.Count), Ticks: g.Sum(c => c.Value.Ticks), Still: g.Sum(c => c.Value.StillTicks)))
                    .OrderByDescending(c => c.Ticks).ToList();
                var total = causes.Sum(c => c.Ticks);
                foreach (var cause in causes)
                {
                    var seconds = cause.Ticks * BattleBatchArena.TickSeconds;
                    text.Append($"| {label} | {cause.Name} | {(float)cause.Count / records.Count:F1} | {seconds / records.Count:F1}초 | {Percent(cause.Ticks, total)} | {seconds / cause.Count:F2}초 | {Percent(cause.Still, cause.Ticks)} |\n");
                }
            }
        }

        private static void AppendSeeds(StringBuilder text, string label, IEnumerable<BattleBatchRecord> records)
        {
            var seeds = records.Take(MaxSeeds).Select(r => r.Seed).ToList();
            if (seeds.Count > 0) text.Append($"- {label}의 seed: {string.Join(", ", seeds)}\n");
        }

        private static int Count(IEnumerable<BattleBatchRecord> records, BattleBatchOutcome outcome) => records.Count(r => r.Outcome == outcome);
        private static string Rate(IReadOnlyCollection<BattleBatchRecord> records, BattleBatchOutcome outcome) => Percent(Count(records, outcome), records.Count);
        private static string Percent(int count, int total) => total == 0 ? "-" : $"{100f * count / total:F1}%";
    }
}
