using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>대화 대상 한 명(상단 일원 또는 동행 인물).</summary>
    public readonly struct TalkTarget
    {
        public string Id { get; }
        public string Name { get; }
        public TalkTarget(string id, string name) { Id = id; Name = name ?? id; }
    }

    /// <summary>주제 한 줄. KeywordId null = "대화"(일반 대화).</summary>
    public readonly struct TalkTopic
    {
        public string KeywordId { get; }
        public string Name { get; }
        public bool Heard { get; }
        public TalkTopic(string keywordId, string name, bool heard) { KeywordId = keywordId; Name = name; Heard = heard; }
    }

    /// <summary>고른 대화와, 끝까지 재생됐을 때 이력에 남길 Id 목록(반복 대사는 빈 목록).</summary>
    public sealed class TalkPick
    {
        public DialogueEntry Entry { get; }
        public IReadOnlyList<string> RecordIds { get; }
        public TalkPick(DialogueEntry entry, IReadOnlyList<string> recordIds) { Entry = entry; RecordIds = recordIds; }
    }

    public sealed class PlayerTalkPickInputs
    {
        public IReadOnlyList<DialogueEntry> Dialogues = Array.Empty<DialogueEntry>();
        public IEncounterHistoryReader History;
        public IPlayerTalkStateReader State;
        public EncounterConditionRegistry Conditions;
        public EncounterConditionContext Context;
        public Func<float> Random01 = () => 0f;
    }

    /// <summary>
    /// 플레이어 대화 고르기(설계 145 §4) - 대상 목록, 주제 목록, "대화"·키워드를 골랐을 때 재생할 대화. 순수 함수라 규칙을 EditMode로 검증한다.
    /// 반복 대사는 단계마다 조건 성립 후보를 가중치 추첨하고 없으면 다음 단계로 간다 - 공용 Placeholder(대상·대상 열 빈칸)가 마지막 받침이다.
    /// </summary>
    public static class PlayerTalkSelector
    {
        public const string KeywordRecordPrefix = "talkkw:";
        public const string TalkTopicName = "대화";

        /// <summary>키워드 청취 기록 Id - 대상별 게임 전체 1회(설계 145 §3.4). 조건 seen:으로도 쓸 수 있다.</summary>
        public static string KeywordRecordId(string keywordId, string targetId) => $"{KeywordRecordPrefix}{keywordId}@{targetId}";

        public static IReadOnlyList<TalkTarget> Targets(IReadOnlyList<CrewMember> crew, IReadOnlyList<string> companions, Func<string, string> nameOf)
        {
            var list = new List<TalkTarget>();
            var seen = new HashSet<string>();
            if (crew != null)
            {
                foreach (var member in crew) if (seen.Add(member.CharacterId)) list.Add(new TalkTarget(member.CharacterId, member.Name));
            }
            if (companions != null)
            {
                foreach (var id in companions) if (seen.Add(id)) list.Add(new TalkTarget(id, nameOf?.Invoke(id)));
            }
            return list;
        }

        public static IReadOnlyList<TalkTopic> Topics(string targetId, IPlayerTalkStateReader state, IKeywordCatalogReader catalog, IEncounterHistoryReader history)
        {
            var list = new List<TalkTopic> { new(null, TalkTopicName, false) };
            if (state == null) return list;
            var heard = new List<TalkTopic>();
            foreach (var held in state.KeywordsOf(targetId))
            {
                var name = catalog != null && catalog.TryGetKeyword(held.KeywordId, out var entry) && !string.IsNullOrEmpty(entry.Name) ? entry.Name : held.KeywordId;
                var isHeard = history != null && history.HasOccurred(KeywordRecordId(held.KeywordId, targetId));
                (isHeard ? heard : list).Add(new TalkTopic(held.KeywordId, name, isHeard));
            }
            list.AddRange(heard);
            return list;
        }

        public static TalkPick PickTalk(string targetId, PlayerTalkPickInputs inputs)
        {
            if (inputs.State != null && inputs.State.TryGetTopConfirmed(targetId, out var confirmedId))
            {
                var confirmed = Find(inputs, d => d.Occurrence == DialogueOccurrence.TalkConfirmed && d.Id == confirmedId && Speaks(d, targetId));
                // 행이 없거나 조건이 안 맞거나 다른 대상의 확정 대화면 확정이 없는 것처럼 랜덤으로 간다(설계 145 §4.3).
                if (confirmed != null)
                {
                    if (!inputs.History.OccurredThisTrip(confirmed.Id)) return new TalkPick(confirmed, new[] { confirmed.Id });
                    return Repeat(targetId, confirmed.Id, inputs);
                }
            }

            var randoms = Filter(inputs, d => d.Occurrence == DialogueOccurrence.Talk && Speaks(d, targetId) && !EncounterCandidatePicker.IsDialogueExhausted(d, inputs.History));
            var random = EncounterCandidatePicker.PickWeighted(randoms, d => d.Weight, inputs.Random01);
            if (random != null) return new TalkPick(random, new[] { random.Id });
            return Repeat(targetId, null, inputs);
        }

        public static TalkPick PickKeyword(string targetId, string keywordId, PlayerTalkPickInputs inputs)
        {
            var recordId = KeywordRecordId(keywordId, targetId);
            if (inputs.History.HasOccurred(recordId)) return Repeat(targetId, keywordId, inputs);

            var reaction = PickStage(inputs, d => d.Occurrence == DialogueOccurrence.TalkKeyword && d.Keyword == keywordId && Speaks(d, targetId))
                           ?? PickStage(inputs, d => d.Occurrence == DialogueOccurrence.TalkKeyword && d.Keyword == keywordId && d.Speakers.Count == 0)
                           ?? PickStage(inputs, d => d.Occurrence == DialogueOccurrence.TalkKeyword && string.IsNullOrEmpty(d.Keyword) && d.Speakers.Count == 0);
            return reaction == null ? null : new TalkPick(reaction, new[] { reaction.Id, recordId });
        }

        // 반복 대사 단계(설계 145 §4.5). repeatOf null = 바로 캐릭터 공용 단계.
        private static TalkPick Repeat(string targetId, string repeatOf, PlayerTalkPickInputs inputs)
        {
            DialogueEntry line = null;
            if (!string.IsNullOrEmpty(repeatOf))
            {
                line = PickStage(inputs, d => d.Occurrence == DialogueOccurrence.TalkRepeat && d.RepeatOf == repeatOf && Speaks(d, targetId))
                       ?? PickStage(inputs, d => d.Occurrence == DialogueOccurrence.TalkRepeat && d.RepeatOf == repeatOf && d.Speakers.Count == 0);
            }
            line ??= PickStage(inputs, d => d.Occurrence == DialogueOccurrence.TalkRepeat && string.IsNullOrEmpty(d.RepeatOf) && Speaks(d, targetId))
                     ?? PickStage(inputs, d => d.Occurrence == DialogueOccurrence.TalkRepeat && string.IsNullOrEmpty(d.RepeatOf) && d.Speakers.Count == 0);
            return line == null ? null : new TalkPick(line, Array.Empty<string>());
        }

        private static DialogueEntry PickStage(PlayerTalkPickInputs inputs, Func<DialogueEntry, bool> match)
            => EncounterCandidatePicker.PickWeighted(Filter(inputs, match), d => d.Weight, inputs.Random01);

        private static DialogueEntry Find(PlayerTalkPickInputs inputs, Func<DialogueEntry, bool> match)
        {
            var list = Filter(inputs, match);
            return list.Count > 0 ? list[0] : null;
        }

        private static List<DialogueEntry> Filter(PlayerTalkPickInputs inputs, Func<DialogueEntry, bool> match)
        {
            var list = new List<DialogueEntry>();
            if (inputs.Dialogues == null) return list;
            foreach (var d in inputs.Dialogues)
            {
                if (!match(d)) continue;
                if (inputs.Conditions != null && !inputs.Conditions.EvaluateAll(d.Conditions, inputs.Context)) continue;
                list.Add(d);
            }
            return list;
        }

        private static bool Speaks(DialogueEntry entry, string targetId)
        {
            if (entry.Speakers == null) return false;
            foreach (var s in entry.Speakers) if (s == targetId) return true;
            return false;
        }
    }
}
