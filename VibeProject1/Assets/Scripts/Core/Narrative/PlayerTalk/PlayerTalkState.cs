using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 플레이어 대화 상태(설계 145 §3) - 키워드 보유·확정 대화 스택·동행. 순수 C#이라 규칙을 EditMode로 검증한다(PlayerTalkManager가 감싼다).
    /// 공용 키워드는 대상별로 복사하지 않고 전체 집합 + 대상별 제외로 둔다 - 나중에 합류한 대상에게도 보여야 해서다(기획 144 §8.1).
    /// 청취 기록은 여기 없다 - 이력 저장소(게임 전체·이번 회차)가 이미 같은 일을 한다(설계 145 §3.4).
    /// </summary>
    public sealed class PlayerTalkState : IPlayerTalkStateReader, IPlayerTalkStateWriter, IPlayerTalkStateChangeSignal, ICompanionStore
    {
        private sealed class ConfirmedItem
        {
            public string DialogueId;
            public int Priority;
            public int Sequence;
        }

        private readonly Dictionary<string, int> common = new();
        private readonly Dictionary<string, HashSet<string>> commonExcluded = new();   // 키워드 → 제외 대상
        private readonly Dictionary<string, Dictionary<string, int>> special = new();  // 대상 → (키워드 → 번호)
        private readonly Dictionary<string, List<ConfirmedItem>> confirmed = new();
        private readonly List<string> companions = new();
        private int nextOrder;
        private int nextSequence;

        public event Action Changed;

        public IReadOnlyList<string> Companions => companions;
        public bool IsCompanion(string personId) => companions.Contains(personId);

        public IReadOnlyList<HeldKeyword> KeywordsOf(string targetId)
        {
            var list = new List<HeldKeyword>();
            foreach (var pair in common)
            {
                if (commonExcluded.TryGetValue(pair.Key, out var excluded) && excluded.Contains(targetId)) continue;
                list.Add(new HeldKeyword(pair.Key, pair.Value));
            }
            if (targetId != null && special.TryGetValue(targetId, out var own))
            {
                foreach (var pair in own) if (!common.ContainsKey(pair.Key)) list.Add(new HeldKeyword(pair.Key, pair.Value));
            }
            list.Sort((a, b) => a.Order.CompareTo(b.Order));
            return list;
        }

        public bool TryGetTopConfirmed(string targetId, out string dialogueId)
        {
            dialogueId = null;
            if (targetId == null || !confirmed.TryGetValue(targetId, out var items) || items.Count == 0) return false;
            dialogueId = items[0].DialogueId;
            return true;
        }

        public IReadOnlyList<string> ConfirmedOf(string targetId)
        {
            var list = new List<string>();
            if (targetId != null && confirmed.TryGetValue(targetId, out var items)) foreach (var item in items) list.Add(item.DialogueId);
            return list;
        }

        public bool AddKeyword(string keywordId, KeywordScope scope, string targetId)
        {
            if (string.IsNullOrEmpty(keywordId)) return false;
            if (scope == KeywordScope.Common)
            {
                if (!common.ContainsKey(keywordId)) common[keywordId] = nextOrder++;
                if (targetId != null && commonExcluded.TryGetValue(keywordId, out var excluded)) excluded.Remove(targetId);
            }
            else
            {
                if (string.IsNullOrEmpty(targetId)) return false;
                if (!special.TryGetValue(targetId, out var own)) special[targetId] = own = new Dictionary<string, int>();
                if (!own.ContainsKey(keywordId)) own[keywordId] = nextOrder++;
            }
            Changed?.Invoke();
            return true;
        }

        public void RemoveKeyword(string keywordId, string targetId)
        {
            if (targetId == null)
            {
                common.Remove(keywordId);
                commonExcluded.Remove(keywordId);
                foreach (var own in special.Values) own.Remove(keywordId);
            }
            else
            {
                if (common.ContainsKey(keywordId))
                {
                    if (!commonExcluded.TryGetValue(keywordId, out var excluded)) commonExcluded[keywordId] = excluded = new HashSet<string>();
                    excluded.Add(targetId);
                }
                if (special.TryGetValue(targetId, out var own)) own.Remove(keywordId);
            }
            Changed?.Invoke();
        }

        public void AddConfirmed(string targetId, string dialogueId, int priority, TalkConfirmMode mode)
        {
            if (string.IsNullOrEmpty(targetId) || string.IsNullOrEmpty(dialogueId)) return;
            if (!confirmed.TryGetValue(targetId, out var items)) confirmed[targetId] = items = new List<ConfirmedItem>();
            // 같은 대화가 스택에 둘 있지 않게 먼저 뺀다(설계 145 §3.3).
            items.RemoveAll(i => i.DialogueId == dialogueId);
            // replace = 같거나 낮은 우선순위(값이 같거나 큼)만 지운다 - 더 높은 것은 남긴다(기획 144 §7.1, 2026-12-07 결정).
            if (mode == TalkConfirmMode.Replace) items.RemoveAll(i => i.Priority >= priority);
            items.Add(new ConfirmedItem { DialogueId = dialogueId, Priority = priority, Sequence = nextSequence++ });
            // 맨 위 = 값이 작은 것(1이 최상), 같으면 나중 추가.
            items.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : b.Sequence.CompareTo(a.Sequence));
            Changed?.Invoke();
        }

        public void RemoveConfirmed(string targetId, string dialogueId)
        {
            if (targetId == null || !confirmed.TryGetValue(targetId, out var items)) return;
            if (items.RemoveAll(i => i.DialogueId == dialogueId) > 0) Changed?.Invoke();
        }

        public void SetCompanion(string personId, bool on)
        {
            if (string.IsNullOrEmpty(personId)) return;
            if (on && !companions.Contains(personId)) companions.Add(personId);
            if (!on) companions.Remove(personId);
            Changed?.Invoke();
        }

        public void Clear()
        {
            common.Clear();
            commonExcluded.Clear();
            special.Clear();
            confirmed.Clear();
            companions.Clear();
            nextOrder = 0;
            nextSequence = 0;
            Changed?.Invoke();
        }
    }
}
