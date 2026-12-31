using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>이벤트·대화 발생 정보 조회(설계 87 §3.1).</summary>
    public interface IEncounterContentReader
    {
        IReadOnlyList<EventEntry> Events { get; }
        /// <summary>발생 장소별 이벤트(테이블 순서, 설계 109 §3.1).</summary>
        IReadOnlyList<EventEntry> EventsAt(EventPlace place);
        IReadOnlyList<DialogueEntry> Dialogues { get; }
        IReadOnlyList<PersonEntry> People { get; }
        bool TryGetEvent(string id, out EventEntry entry);
        bool TryGetDialogue(string id, out DialogueEntry entry);
        bool TryGetPerson(string id, out PersonEntry entry);
    }

    /// <summary>키워드 정의 조회(설계 145 §2.2). 플레이어 대화만 쓰므로 기존 조회 계약에 섞지 않았다(ISP).</summary>
    public interface IKeywordCatalogReader
    {
        IReadOnlyList<KeywordEntry> Keywords { get; }
        bool TryGetKeyword(string id, out KeywordEntry entry);
    }

    /// <summary>
    /// Encounter 테이블 자산의 Bootstrap 상주 조회자. Id 조회는 등록 시 한 번 사전으로 만든다(매 판정마다 목록을 훑지 않음).
    /// 자산이 없으면(인스톨러 미실행) 빈 목록 - 이벤트·대화가 발생하지 않을 뿐 상행은 정상 진행한다.
    /// </summary>
    public class EncounterContentProvider : MonoBehaviour, IEncounterContentReader, IKeywordCatalogReader, IMiniTalkContentReader, IManagedComponent
    {
        [SerializeField] private EncounterTableAsset table;

        private readonly Dictionary<string, EventEntry> eventsById = new();
        private readonly Dictionary<string, DialogueEntry> dialoguesById = new();
        private readonly Dictionary<string, PersonEntry> peopleById = new();
        private readonly Dictionary<string, KeywordEntry> keywordsById = new();
        private EncounterEventLists eventLists = new(null);

        public IReadOnlyList<EventEntry> Events => table != null ? table.Events : Array.Empty<EventEntry>();
        public IReadOnlyList<DialogueEntry> Dialogues => table != null ? table.Dialogues : Array.Empty<DialogueEntry>();
        public IReadOnlyList<PersonEntry> People => table != null ? table.People : Array.Empty<PersonEntry>();
        public IReadOnlyList<KeywordEntry> Keywords => table != null ? table.Keywords : Array.Empty<KeywordEntry>();
        public IReadOnlyList<MiniTalkEntry> MiniTalks => table != null ? table.MiniTalks : Array.Empty<MiniTalkEntry>();

        public IReadOnlyList<EventEntry> EventsAt(EventPlace place) => eventLists.At(place);

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IEncounterContentReader>(this);
            registrar.Register<IKeywordCatalogReader>(this);
            registrar.Register<IMiniTalkContentReader>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            eventsById.Clear();
            dialoguesById.Clear();
            peopleById.Clear();
            keywordsById.Clear();
            eventLists = new EncounterEventLists(table != null ? table.Events : null);
            if (table == null)
            {
                Debug.LogWarning($"{nameof(EncounterContentProvider)}: Encounter 테이블 자산이 연결되지 않아 이벤트·대화가 발생하지 않는다(Play로 임포트 → Tools > Game > Build Bootstrap Scene).");
                return;
            }
            foreach (var e in table.Events) if (!string.IsNullOrEmpty(e.Id)) eventsById[e.Id] = e;
            foreach (var d in table.Dialogues) if (!string.IsNullOrEmpty(d.Id)) dialoguesById[d.Id] = d;
            foreach (var p in table.People) if (!string.IsNullOrEmpty(p.Id)) peopleById[p.Id] = p;
            foreach (var k in table.Keywords) if (!string.IsNullOrEmpty(k.Id)) keywordsById[k.Id] = k;
        }

        public bool TryGetEvent(string id, out EventEntry entry) => eventsById.TryGetValue(id ?? string.Empty, out entry);
        public bool TryGetDialogue(string id, out DialogueEntry entry) => dialoguesById.TryGetValue(id ?? string.Empty, out entry);
        public bool TryGetPerson(string id, out PersonEntry entry) => peopleById.TryGetValue(id ?? string.Empty, out entry);
        public bool TryGetKeyword(string id, out KeywordEntry entry) => keywordsById.TryGetValue(id ?? string.Empty, out entry);
    }
}
