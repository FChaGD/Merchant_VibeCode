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

            text.Append('\n');
            foreach (var cause in records.Where(r => r.Outcome == BattleBatchOutcome.Defeat).GroupBy(r => r.DefeatCause))
                text.Append($"- 패배 원인 {cause.Key}: {cause.Count()}판\n");
            AppendSeeds(text, "패배한 판", records.Where(r => r.Outcome == BattleBatchOutcome.Defeat));
            AppendSeeds(text, "미결인 판", records.Where(r => r.Outcome == BattleBatchOutcome.Unfinished));
            AppendSeeds(text, "가장 긴 판", records.OrderByDescending(r => r.Seconds).Take(1));
        }

        private static void AppendSeeds(StringBuilder text, string label, IEnumerable<BattleBatchRecord> records)
        {
            var seeds = records.Take(MaxSeeds).Select(r => r.Seed).ToList();
            if (seeds.Count > 0) text.Append($"- {label}의 seed: {string.Join(", ", seeds)}\n");
        }

        private static int Count(IEnumerable<BattleBatchRecord> records, BattleBatchOutcome outcome) => records.Count(r => r.Outcome == outcome);
        private static string Rate(IReadOnlyCollection<BattleBatchRecord> records, BattleBatchOutcome outcome) => Percent(Count(records, outcome), records.Count);
        private static string Percent(int count, int total) => $"{100f * count / total:F1}%";
    }
}
