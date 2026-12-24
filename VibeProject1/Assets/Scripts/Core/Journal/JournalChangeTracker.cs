using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 탭 하나의 갱신 판정과 아직 보지 않은 항목(설계 159 §5) - 직전 내용에 없던 제목·소개·설명 줄이 생기면 갱신이다. 사라지기만 한 것은 새로 볼 내용이 없어 갱신이 아니다.
    /// "물어볼 상대"(Hint)는 일행이 늘 때마다 바뀌므로 세지 않는다. 내용에서 빠진 항목은 안 본 표시도 함께 빠져, 새 게임 때 따로 초기화하지 않는다.
    /// </summary>
    public sealed class JournalChangeTracker
    {
        private readonly HashSet<string> unseen = new();
        private HashSet<string> known = new();

        public bool HasUnseen => unseen.Count > 0;
        public bool IsUnseen(string entryId) => unseen.Contains(entryId);
        public void MarkSeen(string entryId) => unseen.Remove(entryId);

        public bool Update(IReadOnlyList<JournalSection> sections)
        {
            var current = new HashSet<string>();
            var entryIds = new HashSet<string>();
            var updated = false;
            foreach (var section in sections)
            {
                foreach (var entry in section.Entries)
                {
                    entryIds.Add(entry.Id);
                    var isNew = Add(current, entry.Id, entry.Title);
                    isNew |= Add(current, entry.Id, entry.Flavor);
                    foreach (var line in entry.Body) isNew |= Add(current, entry.Id, line);
                    if (isNew) unseen.Add(entry.Id);
                    updated |= isNew;
                }
            }
            unseen.IntersectWith(entryIds);
            known = current;
            return updated;
        }

        // 직전 내용에 없던 줄이면 true.
        private bool Add(HashSet<string> current, string entryId, string text)
        {
            if (text == null) return false;
            var key = $"{entryId}|{text}";
            current.Add(key);
            return !known.Contains(key);
        }
    }
}
