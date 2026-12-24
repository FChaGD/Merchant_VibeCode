using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 정보·지식 탭 화면(설계 159 §6) - 왼쪽 분류·항목 목록, 오른쪽 내용. 두 탭이 하나씩 가져 마지막으로 고른 항목을 따로 기억한다.
    /// 분류 이름과 항목 줄은 원본을 복제해 재사용한다.
    /// </summary>
    public class JournalPageView : MonoBehaviour
    {
        private const string EmptyText = "값 없음";

        [SerializeField] private RectTransform listContent;
        [SerializeField] private TMP_Text headerTemplate;
        [SerializeField] private JournalRowView rowTemplate;
        [SerializeField] private RectTransform detailContent;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text flavorLabel;
        [SerializeField] private TMP_Text bodyLabel;

        private readonly List<TMP_Text> headers = new();
        private readonly List<JournalRowView> rows = new();
        private IReadOnlyList<JournalSection> sections;
        private string selectedId;
        private Action<string> onSeen;

        /// <param name="isNew">아직 보지 않은 항목인지.</param>
        /// <param name="onSeen">내용이 펼쳐진 항목을 알린다.</param>
        public void Show(IReadOnlyList<JournalSection> newSections, Func<string, bool> isNew, Action<string> onSeen)
        {
            sections = newSections;
            this.onSeen = onSeen;
            BuildList();
            // 탭을 열 때 저절로 펼쳐지는 항목은 아이콘을 남겨 바뀐 줄 알 수 있게 한다 - 다음에 열면 사라진다.
            var opened = JournalResolver.Select(sections, selectedId)?.Id;
            foreach (var row in rows)
            {
                if (row.gameObject.activeSelf) row.SetNew(isNew(row.EntryId), pulse: row.EntryId != opened);
            }
            Select(selectedId);
        }

        public void ResetSelection() => selectedId = null;

        private void BuildList()
        {
            var headerCount = 0;
            var rowCount = 0;
            foreach (var section in sections)
            {
                var header = GetOrAdd(headers, headerTemplate, headerCount++);
                header.text = section.Name;
                foreach (var entry in section.Entries) GetOrAdd(rows, rowTemplate, rowCount++).Bind(entry.Id, entry.Title, HandleRowClicked);
            }
            for (var i = headerCount; i < headers.Count; i++) headers[i].gameObject.SetActive(false);
            for (var i = rowCount; i < rows.Count; i++) rows[i].gameObject.SetActive(false);
        }

        // 분류와 항목이 번갈아 놓이므로 쓸 때마다 맨 뒤로 보내 순서를 맞춘다.
        private T GetOrAdd<T>(List<T> pool, T template, int index) where T : Component
        {
            if (index == pool.Count) pool.Add(Instantiate(template, listContent));
            var item = pool[index];
            item.gameObject.SetActive(true);
            item.transform.SetAsLastSibling();
            return item;
        }

        private void HandleRowClicked(string entryId)
        {
            foreach (var row in rows) if (row.EntryId == entryId) row.SetNew(false, false);
            Select(entryId);
        }

        private void Select(string entryId)
        {
            var entry = JournalResolver.Select(sections, entryId);
            // 빈 목록에서는 기억을 지우지 않는다 - 다음에 항목이 다시 보이면 그대로 고른다.
            if (entry != null) selectedId = entry.Id;
            foreach (var row in rows) row.SetSelected(entry != null && row.EntryId == entry.Id);

            titleLabel.text = entry != null ? entry.Title : EmptyText;
            SetOptional(flavorLabel, entry?.Flavor);
            SetOptional(bodyLabel, entry != null ? BodyText(entry) : null);
            detailContent.anchoredPosition = Vector2.zero;
            if (entry != null) onSeen?.Invoke(entry.Id);
        }

        private static string BodyText(JournalEntry entry)
        {
            var body = string.Join("\n", entry.Body);
            if (entry.Hint == null) return body;
            return body.Length > 0 ? entry.Hint + "\n" + body : entry.Hint;
        }

        private static void SetOptional(TMP_Text label, string text)
        {
            label.text = text ?? string.Empty;
            label.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }
    }
}
