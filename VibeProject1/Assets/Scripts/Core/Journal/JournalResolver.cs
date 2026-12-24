using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core
{
    /// <summary>
    /// 표 + 조건 → 보이는 항목(설계 159 §4.2). 얻은 항목을 따로 저장하지 않고 이력 조건으로 매번 계산한다 - 새 게임 초기화나 저장 대상이 늘지 않는다.
    /// </summary>
    public static class JournalResolver
    {
        /// <summary>키워드 분류 - 항목을 표에 적지 않고 현재 일행이 가진 키워드로 채운다(설계 159 §4.3).</summary>
        public const string KeywordCategoryId = "keyword";
        public const string KeywordEntryPrefix = "keyword:";

        public static IReadOnlyList<JournalSection> Resolve(JournalTable table, JournalTab tab, Func<string, bool> isMet, IReadOnlyList<JournalKeyword> keywords)
        {
            var sections = new List<JournalSection>();
            foreach (var category in table.Categories.Where(c => c.Tab == tab).OrderBy(c => c.Order))
            {
                var entries = category.Id == KeywordCategoryId ? KeywordEntries(table, isMet, keywords) : TableEntries(table, category.Id, isMet);
                if (entries.Count > 0) sections.Add(new JournalSection(category.Name, entries));
            }
            return sections;
        }

        /// <summary>마지막에 고른 항목이 아직 있으면 그것, 없으면 첫 항목. 보일 항목이 없으면 null.</summary>
        public static JournalEntry Select(IReadOnlyList<JournalSection> sections, string lastId)
        {
            JournalEntry first = null;
            foreach (var section in sections)
            {
                foreach (var entry in section.Entries)
                {
                    if (entry.Id == lastId) return entry;
                    first ??= entry;
                }
            }
            return first;
        }

        private static List<JournalEntry> TableEntries(JournalTable table, string categoryId, Func<string, bool> isMet)
        {
            var result = new List<JournalEntry>();
            foreach (var row in table.Entries.Where(e => e.Category == categoryId).OrderBy(e => e.Order))
            {
                var lines = MetLines(table, row.Id, isMet);
                var title = Last(lines, JournalLineKind.Title);
                if (title != null) result.Add(new JournalEntry(row.Id, title, Last(lines, JournalLineKind.Flavor), Body(lines)));
            }
            return result;
        }

        private static List<JournalEntry> KeywordEntries(JournalTable table, Func<string, bool> isMet, IReadOnlyList<JournalKeyword> keywords)
        {
            var result = new List<JournalEntry>();
            foreach (var keyword in keywords)
            {
                var id = KeywordEntryPrefix + keyword.Id;
                result.Add(new JournalEntry(id, keyword.Name, null, Body(MetLines(table, id, isMet)), "물어볼 상대: " + string.Join(", ", keyword.Askees)));
            }
            return result;
        }

        private static List<JournalLineRow> MetLines(JournalTable table, string entryId, Func<string, bool> isMet) =>
            table.Lines.Where(l => l.Entry == entryId && (string.IsNullOrWhiteSpace(l.Condition) || isMet(l.Condition))).OrderBy(l => l.Order).ToList();

        // 제목·소개는 뒤 줄이 앞 줄을 대신한다("의문의 여자" → "이피네", "현재 위치" → 지역 이름).
        private static string Last(List<JournalLineRow> lines, JournalLineKind kind) => lines.LastOrDefault(l => l.Kind == kind)?.Text;

        private static List<string> Body(List<JournalLineRow> lines) => lines.Where(l => l.Kind == JournalLineKind.Body).Select(l => l.Text).ToList();
    }
}
