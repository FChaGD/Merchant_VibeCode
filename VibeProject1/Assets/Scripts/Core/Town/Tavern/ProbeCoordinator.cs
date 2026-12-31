using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    public readonly struct TavernContact
    {
        public string PersonId { get; }
        public string Name { get; }
        public string PortraitKey { get; }

        public TavernContact(string personId, string name, string portraitKey)
        {
            PersonId = personId;
            Name = name;
            PortraitKey = portraitKey;
        }
    }

    /// <summary>정탐 화면 계약 - 대사·스탠딩·선택지 표시와 클릭.</summary>
    public interface IProbeView : IDialogueStageView, IDialogueOptionsView
    {
        /// <summary>씬이 내려가면 false.</summary>
        bool IsAvailable { get; }
        event Action Clicked;
    }

    /// <summary>주점 화면이 쓰는 정탐 창구(설계 177 §3).</summary>
    public interface ITavernTalk
    {
        /// <summary>지금 이 마을 주점에 있는 상대, 표 순서.</summary>
        List<TavernContact> Contacts();
        bool HasTopic(string personId, ProbeTopic topic);
        /// <summary>이 상대에게 꺼낼 수 있는 키워드(Id, 이름).</summary>
        List<(string Id, string Name)> KeywordsOf(string personId);
        bool TryBegin(string personId, ProbeTopic topic, string keyword);
        /// <summary>행동을 고르는 동안 대사를 멈춘다.</summary>
        void SetChoosing(bool choosing);
        IProbeControl Control { get; }
        ProbeOfferService Offers { get; }
        /// <param name="notices">효과 결과·획득 안내를 띄울 대기열. 선택적.</param>
        void BindView(IProbeView view, AcquisitionNoticeQueue notices);
    }

#if UNITY_EDITOR
    /// <summary>디버그 창 전용 조회·초기화.</summary>
    public interface IProbeDebug
    {
        ProbeDirector Director { get; }
        /// <summary>끝난 마지막 정탐이 있어 진행 상태를 지울 수 있다.</summary>
        bool CanResetLast { get; }
        void ResetLast();
    }
#endif

    /// <summary>
    /// 정탐 규칙(ProbeDirector)을 Bootstrap 수명에 붙인다(설계 177 §3) - 의존성 조회, 프레임 전달, 효과 명령 맥락, 대본 명령 등록만 맡는다.
    /// 효과 결과는 마을 이벤트처럼 획득 안내로 보낸다 - 결과 줄을 대사로 끼우면 반응의 흐름이 끊긴다.
    /// </summary>
    public class ProbeCoordinator : MonoBehaviour, ITavernTalk, IEventEffectHost, IManagedComponent
#if UNITY_EDITOR
        , IProbeDebug
#endif
    {
        private static readonly object ChoosingPause = new();

        private IProbeContentReader content;
        private IProbeProgressStore progress;
        private IPlayerTalkStateReader talkState;
        private IKeywordCatalogReader keywords;
        private ITripCurrentLocationRepository location;
        private IEncounterScriptVariableStore scriptVariables;
        private IEventEffectRouter effects;
        private IDialogueStageRouter stageRouter;
        private IAcquisitionNoticeBinder noticeBinder;
        private IDialogueLineObserver noticeLines;
        private IMiniTalkTrigger miniTalk;
        private IDialogueCommandRegistry registeredOn;
        private EventEffectServices services;
        private RestEncounterContextSource conditionContext;
        private SpeakerDirectory speakers;
        private readonly EncounterConditionRegistry conditions = EncounterConditionRegistry.CreateDefault();
        private ProbeDirector director;
        private DialoguePlaybackController playback;
        private StagedDialogueView stage;
        private IProbeView view;
        private AcquisitionNoticeQueue notices;
        private (string Person, ProbeTopic Topic, string Keyword)? last;

        public IProbeControl Control => director;
        public ProbeOfferService Offers { get; private set; }

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<ITavernTalk>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            registrar.TryResolve(out content);
            registrar.TryResolve(out progress);
            registrar.TryResolve(out talkState);
            registrar.TryResolve(out keywords);
            registrar.TryResolve(out location);
            registrar.TryResolve(out scriptVariables);
            registrar.TryResolve(out effects);
            registrar.TryResolve(out stageRouter);
            registrar.TryResolve(out noticeBinder);
            registrar.TryResolve(out miniTalk);
            noticeLines = registrar.TryResolve(out IAcquisitionNoticeLineSignal lines) ? lines : null;
            registrar.TryResolve(out ICharacterCatalogReader catalog);
            registrar.TryResolve(out IEncounterContentReader people);
            speakers = new SpeakerDirectory(catalog, people);
            conditionContext = new RestEncounterContextSource(registrar);
            services = EventEffectCommandHub.CreateBaseServices(registrar);
            Offers = CreateOffers(registrar);

            director = null;
            if (content == null || progress == null || !registrar.TryResolve(out IDialogueScriptRunner runner) || !registrar.TryResolve(out IDialogueCommandRegistry commands))
            {
                Debug.LogWarning($"{nameof(ProbeCoordinator)}: 정탐 표·진행 저장소·대사 실행기 중 없는 것이 있어 정탐을 할 수 없다(Tools > Game > Build Bootstrap Scene).");
                return;
            }
            registrar.TryResolve(out IFatalErrorReporter fatal);
            director = new ProbeDirector(new ProbeDirectorSources
            {
                Runner = runner,
                HandOver = Offers.TryHandOver,
                Fail = (code, summary, cause) =>
                {
                    if (fatal != null) fatal.Report(new FatalError(code, summary, cause));
                    else Debug.LogError($"[{code}] {summary} {cause}");
                },
                Warn = message => Debug.LogWarning(message),
            });
            director.Finished += HandleFinished;
            if (commands == registeredOn) return;   // 같은 실행기에 같은 이름을 다시 등록하면 Yarn 오류
            ProbeCommands.Register(commands, () => director);
            registeredOn = commands;
        }

        public void BindView(IProbeView newView, AcquisitionNoticeQueue newNotices)
        {
            if (view != null) view.Clicked -= HandleClicked;
            director?.BindPlayback(null);
            view = newView;
            notices = newNotices;
            playback = null;
            if (newView == null) return;
            newView.Clicked += HandleClicked;
            stage = new StagedDialogueView(newView, new SpeakerPresentation(speakers.NameOf, speakers.PortraitKeyOf), newView, noticeLines);
            playback = new DialoguePlaybackController(stage, DialoguePlaybackOptions.Event);
            director?.BindPlayback(playback);
        }

        public List<TavernContact> Contacts()
        {
            var list = new List<TavernContact>();
            if (content == null || location == null) return list;
            var context = conditionContext.Build();
            foreach (var row in content.Table.Contacts)
            {
                if (row.CityId == location.CurrentCityId && conditions.EvaluateAll(row.Conditions, context))
                    list.Add(new TavernContact(row.PersonId, speakers.NameOf(row.PersonId) ?? row.PersonId, speakers.PortraitKeyOf(row.PersonId)));
            }
            return list;
        }

        public bool HasTopic(string personId, ProbeTopic topic)
            => topic == ProbeTopic.Keyword ? KeywordsOf(personId).Count > 0 : content.Table.Find(personId, topic, null) != null;

        public List<(string Id, string Name)> KeywordsOf(string personId)
        {
            var list = new List<(string, string)>();
            if (talkState == null || keywords == null) return list;
            foreach (var held in talkState.KeywordsOf(personId))
                if (keywords.TryGetKeyword(held.KeywordId, out var entry)) list.Add((entry.Id, entry.Name));
            return list;
        }

        public bool TryBegin(string personId, ProbeTopic topic, string keyword)
        {
            if (director == null || director.IsRunning || view == null || !view.IsAvailable) return false;
            var probe = content.Table.Find(personId, topic, keyword);
            if (probe == null) return false;
            last = (personId, topic, keyword);
            // 범용 대본의 화자는 고른 상대다 - 상행 대화의 공용 대사와 같은 변수를 쓴다.
            scriptVariables?.SetScriptValue(TripDialogueDirector.TalkTargetVariable, personId);
            if (notices != null) noticeBinder?.Bind(notices);
            effects?.Enter(this, services);
            stageRouter?.Enter(stage);
            miniTalk?.SetAdvanceOnlyOnWindow(true);   // 빈 곳 클릭은 정탐 대사가 쓴다
            if (!director.TryBegin(new ProbeSession(content.Table, probe, progress.Of(personId, topic, keyword))))
            {
                HandleFinished();
                return false;
            }
            miniTalk?.Raise(MiniTalkMoments.Probe(probe.Id));
            return true;
        }

        public void SetChoosing(bool choosing) => playback?.SetPaused(ChoosingPause, choosing);

        public bool IsRunning => director != null && director.IsRunning;

        public void PresentResult(string text, Action onDone)
        {
            notices?.Add(text);
            onDone?.Invoke();
        }

        // 주점에는 정리 화면이 없다 - 자리가 모자란 무역품은 임시 보관에 남고 상단 물류품 창에서 정리한다.
        public bool TryShowCargoRecovery(Action onDone) => false;
        public void RequestBattle(Action onVictory) => onVictory?.Invoke();   // 대본 검사가 마을에서 battle을 막는다

#if UNITY_EDITOR
        public ProbeDirector Director => director;

        public bool CanResetLast => last != null && !IsRunning;

        public void ResetLast()
        {
            if (!CanResetLast) return;
            var (person, topic, keyword) = last.Value;
            progress.Clear(person, topic, keyword);
            last = null;
        }
#endif

        private void HandleClicked() => playback?.Click();

        private void HandleFinished()
        {
            effects?.Exit(this);
            stageRouter?.Exit(stage);
            miniTalk?.SetAdvanceOnlyOnWindow(false);
            if (notices == null) return;
            if (view != null && view.IsAvailable) notices.Flush();
            noticeBinder?.Unbind(notices);
        }

        private void Update()
        {
            if (view == null) return;
            if (!view.IsAvailable) BindView(null, null);
            else director?.Tick(GameTime.UnscaledDelta);
        }

        private void OnEnable() => Application.logMessageReceived += HandleLog;
        private void OnDisable() => Application.logMessageReceived -= HandleLog;

        // Yarn은 대본 오류를 로그로만 남긴다(TownEventCoordinator와 같은 이유).
        private void HandleLog(string message, string stackTrace, LogType type)
        {
            if (DialogueErrorWatch.IsScriptError(stackTrace, type)) director?.NoteScriptError(message);
        }

        private static ProbeOfferService CreateOffers(IDependencyResolver registrar)
        {
            var offers = new ProbeOfferSources();
            if (registrar.TryResolve(out IEquipmentInventoryRepository equipment)) offers.Personal.Add((equipment, equipment));
            if (registrar.TryResolve(out IConsumableInventoryRepository consumables)) offers.Personal.Add((consumables, consumables));
            if (registrar.TryResolve(out IPersonalItemInventoryRepository personal)) offers.Personal.Add((personal, personal));
            registrar.TryResolve(out offers.Cargo);
            registrar.TryResolve(out offers.CargoSettlement);
            registrar.TryResolve(out offers.Gold);
            registrar.TryResolve(out offers.Quests);
            if (registrar.TryResolve(out IGoldItemInfo goldItems)) offers.IsGoldItem = goldItems.IsGoldItem;
            if (registrar.TryResolve(out IItemPriceReader prices)) offers.PriceOf = prices.PriceOf;
            return new ProbeOfferService(offers);
        }
    }
}
