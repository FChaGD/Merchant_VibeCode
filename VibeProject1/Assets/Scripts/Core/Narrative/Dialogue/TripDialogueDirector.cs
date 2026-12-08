using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>진행자가 쓰는 값·서비스 묶음. 테스트가 필요한 것만 채우도록 기본값을 둔다.</summary>
    public sealed class TripDialogueSources
    {
        public IEncounterContentReader Content;
        public IEncounterHistoryReader History;
        public IEncounterHistoryWriter HistoryWriter;
        /// <summary>무대 연출 명령(설계 140 §5.2) - 없으면 stand/unstand가 경고만 낸다.</summary>
        public IDialogueStageRouter StageRouter;
        public IDialogueScriptRunner Runner;
        public EncounterConditionRegistry Conditions = EncounterConditionRegistry.CreateDefault();
        public Func<EncounterConditionContext> Context = () => default;
        public Func<string, bool> IsHired = _ => true;
        public Func<IReadOnlyList<CrewMember>> Crew = () => Array.Empty<CrewMember>();
        public Func<string, string> NameOf = _ => null;
        /// <summary>인물 그림 키(설계 140 §5.4) - 외부 인물 IllustrationKey. None = 그림 없이 이름만.</summary>
        public Func<string, string> PortraitKeyOf = _ => null;
        public Func<float> Random01 = () => 0.99f;
        /// <summary>무작위 대화 허용(설계 138 §4.3) - 시나리오 이동은 거짓.</summary>
        public Func<bool> AllowRandom = () => true;
        public Func<bool> IsHalted = () => false;
        /// <summary>플레이어 대화 상태(설계 145 §3) - 없으면 키워드·확정 대화·동행 없이 상단 일원과 랜덤·반복 대사만.</summary>
        public IPlayerTalkStateReader TalkState;
        public IPlayerTalkStateChangeSignal TalkChanged;
        public IKeywordCatalogReader Keywords;
        /// <summary>재생 직전 `$talk_target`(말을 건 대상 Id)을 넣는다 - 공용 Placeholder 대사의 화자(설계 145 §9).</summary>
        public IEncounterScriptVariableStore ScriptVariables;
        /// <summary>획득 안내 알림(설계 145 §5.2) - 대사 줄마다, 그리고 대본이 끝까지 진행됐을 때(마지막 대사 뒤에 둔 안내).</summary>
        public IAcquisitionNoticeLineSignal Notices;
    }

    /// <summary>
    /// 상행 대화 진행 규칙(설계 88 §3·§4). Unity를 모르는 순수 C# - FieldManager 하위 껍데기(TripDialogueCoordinator)가 신호·프레임을 넘긴다.
    /// - 상황 신호는 다음 20초 검사까지 쌓아 두고, 검사 때 대화가 진행 중이면 그냥 버린다(소멸).
    /// - 예외: 전투 후 대화는 20초 검사를 기다리지 않는다. 상행 재개(전투 종료 신호)부터 상행 시간 5초 뒤에 전투 후 대화만 찾는다 - 랜덤 대화로 대체하지 않는다.
    ///   상행 시간으로 세는 이유는 판정 시계와 같이 정지 중엔 멈추게 하기 위해서다. 그 사이 정지·상행 종료가 오면 취소한다.
    /// - 상행 정지(전투·이벤트)·상행 종료 = 즉시 종료(기록 없음). 모달 화면(정비창·방향성 지시) = 일시정지.
    /// - 끝까지 진행한 대화는 종류와 무관하게 기록한다(조건 seen용 - 횟수 제한은 후보 거르기가 종류별로 판단).
    /// 대사 재생 상태(DialoguePlaybackController)는 대화마다 새로 만든다 - 이전 대화의 일시정지·선택지 상태가 남지 않게.
    /// </summary>
    public sealed class TripDialogueDirector : ITripDialogueStatus, ITripDialogueInterrupt
    {
        public const string TalkTargetVariable = "$talk_target";
        private static readonly object ModalPauseReason = new();
        private static readonly DialogueTrigger[] AfterBattleOnly = { DialogueTrigger.AfterBattle };
        public const float AfterBattleDelaySeconds = 5f;

        private sealed class Run
        {
            public DialogueEntry Entry;
            public DialoguePlaybackController Controller;
            public StagedDialogueView Stage;
            /// <summary>끝까지 재생됐을 때 대화 Id 외에 더 남길 기록(키워드 청취, 설계 145 §3.4).</summary>
            public IReadOnlyList<string> ExtraRecords;
        }

        private readonly TripDialogueSources sources;
        private readonly SpeakerPresentation speakers;
        private readonly List<DialogueTrigger> pending = new();
        private ITripDialogueView dialogueView;
        private IManualTalkView manualView;
        private Run current;
        private bool modalOpen;
        private float afterBattleRemaining = -1f; // 음수 = 대기 없음
        // 열린 목록 상태 - 상태가 바뀌면 지금 보이는 단계를 다시 그린다. listOpen=false면 닫힘, openTarget=null이면 대상 목록.
        private bool listOpen;
        private string openTarget;
        private string openTargetName;

        public TripDialogueDirector(TripDialogueSources sources)
        {
            this.sources = sources;
            speakers = new SpeakerPresentation(sources.NameOf, sources.PortraitKeyOf);
            if (sources.TalkChanged != null) sources.TalkChanged.Changed += RefreshOpenList;
        }

        /// <summary>상주 상태 구독 해제 - 조율자가 진행자를 새로 만들기 전에 부른다.</summary>
        public void Detach()
        {
            if (sources.TalkChanged != null) sources.TalkChanged.Changed -= RefreshOpenList;
        }

        public bool IsRunning => current != null;
        public string CurrentDialogueId => current?.Entry.Id;
        public IReadOnlyList<DialogueTrigger> PendingTriggers => pending;
        public float AfterBattleSecondsRemaining => afterBattleRemaining;

        /// <summary>이전 씬 화면으로 진행 중이던 대화는 화면을 건드리지 않고 끝낸다 - 그 화면은 씬과 함께 이미 파괴됐을 수 있다.</summary>
        public void BindViews(ITripDialogueView newDialogueView, IManualTalkView newManualView)
        {
            StopCurrent(hideView: false);
            if (dialogueView != null) dialogueView.Clicked -= Click;
            if (manualView != null)
            {
                manualView.OpenRequested -= HandleOpenRequested;
                manualView.MemberChosen -= HandleMemberChosen;
                manualView.TopicChosen -= HandleTopicChosen;
                manualView.BackRequested -= HandleBack;
                manualView.ListClosed -= HandleListClosed;
            }
            listOpen = false;

            dialogueView = newDialogueView;
            manualView = newManualView;
            if (dialogueView != null) dialogueView.Clicked += Click;
            if (manualView != null)
            {
                manualView.OpenRequested += HandleOpenRequested;
                manualView.MemberChosen += HandleMemberChosen;
                manualView.TopicChosen += HandleTopicChosen;
                manualView.BackRequested += HandleBack;
                manualView.ListClosed += HandleListClosed;
            }
            RefreshTalkAllowed();
        }

        public void OnMilestone(TripMilestone milestone)
        {
            switch (milestone)
            {
                case TripMilestone.TripStarted:
                    pending.Clear();
                    afterBattleRemaining = -1f;
                    pending.Add(DialogueTrigger.Departure);
                    break;
                case TripMilestone.TripEnded:
                    StopCurrent(hideView: true);
                    pending.Clear();
                    afterBattleRemaining = -1f;
                    CloseList();
                    break;
                case TripMilestone.BattleEnded:
                    afterBattleRemaining = AfterBattleDelaySeconds;
                    break;
                default:
                    if (TripDialogueSelector.TryMapMilestone(milestone, out var trigger)) pending.Add(trigger);
                    break;
            }
        }

        public void OnDialogueCheck()
        {
            if (IsRunning || dialogueView == null)
            {
                pending.Clear();
                return;
            }
            var entry = TripDialogueSelector.PickForCheck(pending, sources.Content.Dialogues, sources.History, IsSpeakerAvailable, sources.Conditions, sources.Context(), sources.Random01, sources.AllowRandom());
            pending.Clear();
            if (entry != null) Start(entry);
        }

        /// <summary>
        /// 진행률 확정 대화 판정(설계 140 §3). 20초 대화 검사로는 20% 지점이 크게 늦어 이벤트 검사 주기(5초)에 붙인다. 진행 중·정지 중이면 건너뛴다 -
        /// 같은 판정의 이벤트가 상행을 멈춰 대화가 끊기면 기록되지 않아 다음 판정에 다시 나온다.
        /// </summary>
        public void OnFixedCheck()
        {
            if (IsRunning || dialogueView == null || sources.IsHalted()) return;
            var entry = TripDialogueSelector.PickFixed(sources.Content.Dialogues, sources.History, IsSpeakerAvailable, sources.Conditions, sources.Context());
            if (entry != null) Start(entry);
        }

        /// <summary>상행 시간 진행(정지 중·도착 틱엔 오지 않는다). 전투 후 대화 대기만 센다.</summary>
        public void AdvanceTripTime(float deltaSeconds)
        {
            if (afterBattleRemaining < 0f) return;
            afterBattleRemaining -= deltaSeconds;
            if (afterBattleRemaining > 0f) return;
            afterBattleRemaining = -1f;
            if (IsRunning || dialogueView == null) return;
            var entry = TripDialogueSelector.PickTriggered(AfterBattleOnly, sources.Content.Dialogues, sources.History, IsSpeakerAvailable, sources.Conditions, sources.Context());
            if (entry != null) Start(entry);
        }

        public void OnHaltStarted()
        {
            afterBattleRemaining = -1f;
            StopCurrent(hideView: true);
            CloseList();
            RefreshTalkAllowed();
        }

        /// <summary>
        /// 도착 시퀀스 진입(설계 145 §7) - 재생 중인 상행 대화(플레이어·자동 모두)를 끊고 목록을 닫는다. 상행 정지와 같이 기록하지 않는다(끊긴 대화는 다음에 처음부터).
        /// 도착 이벤트는 상행 정지 신호를 내지 않아 따로 둔다.
        /// </summary>
        public void StopForArrival()
        {
            afterBattleRemaining = -1f;
            pending.Clear();
            StopCurrent(hideView: true);
            CloseList();
            RefreshTalkAllowed();
        }

        public void OnHaltEnded() => RefreshTalkAllowed();

        public void SetModalOpen(bool open)
        {
            modalOpen = open;
            current?.Controller.SetPaused(ModalPauseReason, open);
        }

        public void Tick(float deltaSeconds) => current?.Controller.Tick(deltaSeconds);

        public void Click() => current?.Controller.Click();

        public bool DebugStart(string dialogueId)
        {
            if (!sources.Content.TryGetDialogue(dialogueId, out var entry)) return false;
            StopCurrent(hideView: true);
            return Start(entry);
        }

        private bool Start(DialogueEntry entry, IReadOnlyList<string> extraRecords = null)
        {
            if (dialogueView == null) return false;
            var stage = new StagedDialogueView(dialogueView, speakers, dialogueView, sources.Notices);
            var controller = new DialoguePlaybackController(stage, DialoguePlaybackOptions.Trip);
            if (modalOpen) controller.SetPaused(ModalPauseReason, true);
            var run = new Run { Entry = entry, Controller = controller, Stage = stage, ExtraRecords = extraRecords };
            current = run;
            sources.StageRouter?.Enter(stage);
            if (!sources.Runner.TryRun(entry.YarnNode, controller, completed => Finish(run, completed)))
            {
                sources.StageRouter?.Exit(stage);
                if (current == run) current = null;
                return false;
            }
            CloseList();
            RefreshTalkAllowed();
            return true;
        }

        private void Finish(Run run, bool completed)
        {
            if (completed)
            {
                sources.HistoryWriter?.RecordCompleted(run.Entry.Id);
                if (run.ExtraRecords != null) foreach (var id in run.ExtraRecords) if (id != run.Entry.Id) sources.HistoryWriter?.RecordCompleted(id);
            }
            sources.StageRouter?.Exit(run.Stage);
            if (completed) sources.Notices?.OnScriptCompleted();
            if (current != run) return;
            current = null;
            RefreshTalkAllowed();
        }

        private void StopCurrent(bool hideView)
        {
            if (current == null) return;
            var run = current;
            current = null;
            sources.Runner.Stop();
            if (hideView) run.Controller.Stop();
            RefreshTalkAllowed();
        }

        private void HandleOpenRequested()
        {
            if (!CanTalk) return;
            listOpen = true;
            openTarget = null;
            manualView.ShowMembers(BuildTargets());
        }

        private void HandleMemberChosen(string targetId)
        {
            if (!CanTalk || !listOpen) return;
            openTarget = targetId;
            openTargetName = NameOfTarget(targetId);
            manualView.ShowTopics(openTargetName, BuildTopics(targetId));
        }

        private void HandleBack()
        {
            if (!CanTalk || !listOpen) return;
            openTarget = null;
            manualView.ShowMembers(BuildTargets());
        }

        // "대화"(null) 또는 키워드 - 지금 목록에 있는 주제만 받는다(목록이 열린 사이 명령으로 키워드가 지워졌을 수 있다).
        private void HandleTopicChosen(string keywordId)
        {
            if (!CanTalk || !listOpen || openTarget == null) return;
            var target = openTarget;
            if (keywordId != null && !HasTopic(target, keywordId)) return;
            var inputs = new PlayerTalkPickInputs
            {
                Dialogues = sources.Content.Dialogues,
                History = sources.History,
                State = sources.TalkState,
                Conditions = sources.Conditions,
                Context = sources.Context(),
                Random01 = sources.Random01,
            };
            var pick = keywordId == null ? PlayerTalkSelector.PickTalk(target, inputs) : PlayerTalkSelector.PickKeyword(target, keywordId, inputs);
            CloseList();
            if (pick == null) return;
            sources.ScriptVariables?.SetScriptValue(TalkTargetVariable, target);
            Start(pick.Entry, pick.RecordIds);
        }

        private void HandleListClosed()
        {
            listOpen = false;
            openTarget = null;
        }

        // 주제 목록의 대상이 대상 목록에서 빠졌으면(동행 해제) 대상 목록으로 돌린다 - 남겨 두면 없는 대상과 대화가 재생된다.
        private void RefreshOpenList()
        {
            if (!listOpen || manualView == null) return;
            var targets = BuildTargets();
            if (openTarget != null && !ContainsTarget(targets, openTarget)) openTarget = null;
            if (openTarget == null) manualView.ShowMembers(targets);
            else manualView.ShowTopics(openTargetName, BuildTopics(openTarget));
        }

        private static bool ContainsTarget(IReadOnlyList<TalkTarget> targets, string targetId)
        {
            foreach (var t in targets) if (t.Id == targetId) return true;
            return false;
        }

        private void CloseList()
        {
            listOpen = false;
            openTarget = null;
            manualView?.HideMembers();
        }

        private IReadOnlyList<TalkTarget> BuildTargets()
            => PlayerTalkSelector.Targets(sources.Crew(), sources.TalkState?.Companions, sources.NameOf);

        private IReadOnlyList<TalkTopic> BuildTopics(string targetId)
            => PlayerTalkSelector.Topics(targetId, sources.TalkState, sources.Keywords, sources.History);

        private bool HasTopic(string targetId, string keywordId)
        {
            foreach (var topic in BuildTopics(targetId)) if (topic.KeywordId == keywordId) return true;
            return false;
        }

        private string NameOfTarget(string targetId)
        {
            foreach (var t in BuildTargets()) if (t.Id == targetId) return t.Name;
            return targetId;
        }

        private bool CanTalk => dialogueView != null && manualView != null && !IsRunning && !sources.IsHalted();

        private void RefreshTalkAllowed() => manualView?.SetTalkAllowed(CanTalk);

        // 외부 인물은 고용 판정에서 제외한다(설계 87 §5.2).
        private bool IsSpeakerAvailable(string speakerId) => sources.Content.TryGetPerson(speakerId, out _) || sources.IsHired(speakerId);
    }
}
