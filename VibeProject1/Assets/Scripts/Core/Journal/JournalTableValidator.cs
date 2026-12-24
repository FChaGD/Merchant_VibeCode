using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core
{
    /// <summary>Journal 표 검사(설계 159 §4.5). 어긋난 줄은 화면에서 조용히 빠지므로 임포트에서 모아 던진다.</summary>
    public static class JournalTableValidator
    {
        public static void Validate(JournalTable table)
        {
            var errors = new List<string>();
            var registry = EncounterConditionRegistry.CreateDefault();
            CheckIds("분류", table.Categories.Select(c => c.Id), errors);
            CheckIds("항목", table.Entries.Select(e => e.Id), errors);
            CheckIds("줄", table.Lines.Select(l => l.Id), errors);

            var categories = new HashSet<string>(table.Categories.Select(c => c.Id));
            var entries = new HashSet<string>(table.Entries.Select(e => e.Id));
            foreach (var category in table.Categories)
            {
                if (string.IsNullOrWhiteSpace(category.Name)) errors.Add($"분류 '{category.Id}': 이름이 없다.");
            }

            foreach (var entry in table.Entries)
            {
                if (!categories.Contains(entry.Category)) errors.Add($"항목 '{entry.Id}': 분류 '{entry.Category}'가 없다.");
                if (entry.Category == JournalResolver.KeywordCategoryId) errors.Add($"항목 '{entry.Id}': 키워드 분류는 가진 키워드로 채워져 항목을 적지 않는다.");
                if (!table.Lines.Any(l => l.Entry == entry.Id && l.Kind == JournalLineKind.Title)) errors.Add($"항목 '{entry.Id}': Title 줄이 없어 보이지 않는다.");
            }

            foreach (var line in table.Lines)
            {
                var isKeyword = line.Entry != null && line.Entry.StartsWith(JournalResolver.KeywordEntryPrefix, StringComparison.Ordinal);
                if (!isKeyword && !entries.Contains(line.Entry)) errors.Add($"줄 '{line.Id}': 항목 '{line.Entry}'가 없다.");
                if (isKeyword && line.Kind != JournalLineKind.Body) errors.Add($"줄 '{line.Id}': 키워드 항목에는 Body만 쓴다(이름은 키워드 표에서 온다).");
                if (string.IsNullOrWhiteSpace(line.Text)) errors.Add($"줄 '{line.Id}': 문장이 없다.");
                if (line.Kind == JournalLineKind.Title && string.IsNullOrWhiteSpace(line.Condition)) errors.Add($"줄 '{line.Id}': Title에 조건이 없으면 처음부터 보인다.");
                EncounterConditionTextRules.CheckWithoutPlace($"줄 '{line.Id}'", line.Condition, registry, errors);
            }

            if (errors.Count > 0) throw new FormatException("Journal 테이블 오류:\n" + string.Join("\n", errors));
        }

        private static void CheckIds(string kind, IEnumerable<string> ids, List<string> errors)
        {
            var seen = new HashSet<string>();
            foreach (var id in ids)
            {
                if (string.IsNullOrWhiteSpace(id)) errors.Add($"{kind} Id가 비어 있다.");
                else if (!seen.Add(id)) errors.Add($"{kind} Id '{id}'가 중복됐다.");
            }
        }
    }
}
