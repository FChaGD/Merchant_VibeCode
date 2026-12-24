using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 정보·지식 탭 내용의 Bootstrap 상주 조회자(설계 159 §3). 메뉴가 씬과 무관하게 열려 상주에 둔다. 의존성은 전부 선택적 - 없으면 그 조건·키워드만 빠진다.
    /// </summary>
    public class JournalProvider : MonoBehaviour, IJournalReader, IJournalSeenState, IManagedComponent
    {
        [SerializeField] private JournalTableAsset table;

        private readonly EncounterConditionRegistry conditions = EncounterConditionRegistry.CreateDefault();
        private IEncounterHistoryReader history;
        private IDateReader dateReader;
        private IPlayerTalkStateReader talkState;
        private IKeywordCatalogReader keywords;
        private ICaravanRosterProvider roster;
        private SpeakerDirectory speakers;
        private IEncounterHistoryChangeSignal historySignal;
        private IPlayerTalkStateChangeSignal talkSignal;
        private readonly JournalChangeTracker info = new();
        private readonly JournalChangeTracker knowledge = new();
        private int crewCount;
        private bool warnedMissingTable;

        public event Action<JournalTab> Updated;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IJournalReader>(this);
            registrar.Register<IJournalSeenState>(this);
        }

        public bool HasUnseen(JournalTab tab) => (tab == JournalTab.Knowledge ? knowledge : info).HasUnseen;
        public bool IsUnseen(string entryId) => info.IsUnseen(entryId) || knowledge.IsUnseen(entryId);
        public void MarkSeen(string entryId)
        {
            info.MarkSeen(entryId);
            knowledge.MarkSeen(entryId);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            Unsubscribe();
            registrar.TryResolve(out history);
            registrar.TryResolve(out dateReader);
            registrar.TryResolve(out talkState);
            registrar.TryResolve(out keywords);
            registrar.TryResolve(out roster);
            registrar.TryResolve(out ICharacterCatalogReader characters);
            registrar.TryResolve(out IEncounterContentReader content);
            speakers = new SpeakerDirectory(characters, content);
            if (registrar.TryResolve(out historySignal)) historySignal.Changed += CheckUpdates;
            if (registrar.TryResolve(out talkSignal)) talkSignal.Changed += CheckUpdates;
            if (dateReader != null) dateReader.Changed += CheckUpdates;
            if (roster != null) roster.RosterChanged += HandleRosterChanged;
            crewCount = CrewMember.ListOf(roster, speakers.NameOf).Count;
        }

        // 새 게임 초기화는 내용이 줄기만 해서 갱신으로 세지 않는다 - 기준도 함께 비워지므로 따로 초기화하지 않는다.
        private void CheckUpdates()
        {
            if (table == null) return;
            var infoUpdated = info.Update(Read(JournalTab.Info));
            var knowledgeUpdated = knowledge.Update(Read(JournalTab.Knowledge));
            if (infoUpdated) Updated?.Invoke(JournalTab.Info);
            if (knowledgeUpdated) Updated?.Invoke(JournalTab.Knowledge);
        }

        // 키워드를 가진 인물이 상단에 들어오면 대화 상태는 그대로여도 키워드 항목이 는다. 줄 때는 확인하지 않는다 - 상단원이 동행자로 바뀌면 명단에서
        // 먼저 빠지므로, 그 틈에 확인하면 그대로인 키워드가 새 항목으로 잡힌다.
        private void HandleRosterChanged()
        {
            var count = CrewMember.ListOf(roster, speakers.NameOf).Count;
            var grew = count > crewCount;
            crewCount = count;
            if (grew) CheckUpdates();
        }

        private void Unsubscribe()
        {
            if (historySignal != null) historySignal.Changed -= CheckUpdates;
            if (talkSignal != null) talkSignal.Changed -= CheckUpdates;
            if (dateReader != null) dateReader.Changed -= CheckUpdates;
            if (roster != null) roster.RosterChanged -= HandleRosterChanged;
        }

        private void OnDestroy() => Unsubscribe();

        public IReadOnlyList<JournalSection> Read(JournalTab tab)
        {
            if (table == null)
            {
                if (!warnedMissingTable) Debug.LogWarning($"{nameof(JournalProvider)}: Journal 테이블이 연결되지 않아 정보·지식 탭이 비어 있다(Tools > Game > Table > Import Journal → Build Bootstrap Scene).");
                warnedMissingTable = true;
                return Array.Empty<JournalSection>();
            }
            var context = EncounterConditionContextFactory.CreateGlobal(dateReader != null ? dateReader.Today : default, history);
            return JournalResolver.Resolve(table.Table, tab, c => conditions.EvaluateAll(EncounterConditionParser.Parse(c), context), HeldKeywords());
        }

        private IReadOnlyList<JournalKeyword> HeldKeywords()
        {
            if (talkState == null) return Array.Empty<JournalKeyword>();
            var targets = PlayerTalkSelector.Targets(CrewMember.ListOf(roster, speakers.NameOf), talkState.Companions, speakers.NameOf);
            return JournalKeywordSource.Collect(targets, talkState, id => keywords != null && keywords.TryGetKeyword(id, out var entry) ? entry.Name : null);
        }
    }
}
