using System;

namespace Game.Core
{
    /// <summary>오프닝 배경·화면 효과 화면(설계 141 §5.4·§5.6).</summary>
    public interface IOpeningEffectsView
    {
        void SetVignette(OpeningVignette mode);
        /// <summary>대화 화면 뒤 검은 필터. 다른 UI 위에 얹힐 때만 필요해 배경만 있는 오프닝은 끈다(사용자 결정 2026-12-04).</summary>
        void SetDialogueDim(bool shown);
        /// <summary>이벤트 대화 화면(필터 포함)과 메뉴 버튼을 감춰 배경만 보인다.</summary>
        void SetUIHidden(bool hidden);
        void SetBackground(string key, float fadeSeconds, Action onDone);
    }

    /// <summary>
    /// 오프닝 화면 묶음(설계 141 §5.3) - Hub 이벤트 화면(대화·선택)을 그대로 넘기되 대화 무대가 줄마다 획득 안내 대기열에 알리게 감싼다. 오프닝 연출 명령의 대상이기도 하다.
    /// </summary>
    public sealed class OpeningScreens : IEventEncounterScreens, IOpeningStageTarget
    {
        private readonly IEventEncounterScreens inner;
        private readonly IOpeningEffectsView effects;
        private readonly NoticeStage stage;

        public OpeningScreens(IEventEncounterScreens inner, IAcquisitionNoticeView notices, IOpeningEffectsView effects)
        {
            this.inner = inner;
            this.effects = effects;
            Notices = new AcquisitionNoticeQueue(notices);
            stage = new NoticeStage(inner.DialogueStage, Notices);
        }

        public AcquisitionNoticeQueue Notices { get; }

        public bool IsAvailable => inner.IsAvailable;
        public IDialogueStageView DialogueStage => stage;
        public void ShowDialogue()
        {
            effects?.SetDialogueDim(false);
            inner.ShowDialogue();
        }

        // 같은 화면을 쓰는 휴식 이벤트를 위해 되돌린다.
        public void HideDialogue()
        {
            inner.HideDialogue();
            effects?.SetDialogueDim(true);
        }

        // 선택지도 "다음 대사"다 - 선택지 직전 효과 결과(11·14·17행)가 선택 화면과 함께 뜬다.
        public void ShowChoice(EventChoiceContent content, Action<int> onChosen)
        {
            Notices.Flush();
            inner.ShowChoice(content, onChosen);
        }
        public void HideChoice() => inner.HideChoice();
        public bool TryShowCargoRecovery(Action onDone) => inner.TryShowCargoRecovery(onDone);
        public void OpenFormationViewer() => inner.OpenFormationViewer();
        public void SetEventControls(bool eventActive) => inner.SetEventControls(eventActive);
        public event Action Clicked { add => inner.Clicked += value; remove => inner.Clicked -= value; }
        public event Action FormationViewRequested { add => inner.FormationViewRequested += value; remove => inner.FormationViewRequested -= value; }
        public event Action Reshown { add => inner.Reshown += value; remove => inner.Reshown -= value; }

        public void SetVignette(OpeningVignette mode) => effects?.SetVignette(mode);

        public void SetBackground(string key, float fadeSeconds, Action onDone)
        {
            if (effects == null)
            {
                onDone?.Invoke();
                return;
            }
            if (fadeSeconds <= 0f)
            {
                effects.SetBackground(key, fadeSeconds, onDone);
                return;
            }
            // 전환부터 다음 클릭까지 배경만 보인다(135 4행) - 이전 대사도 닫아 두면 다음 줄이 다시 연다.
            stage.SetVisible(false);
            effects.SetUIHidden(true);
            effects.SetBackground(key, fadeSeconds, () => WaitClick(onDone));
        }

        // 전환이 끝나도 클릭 전에는 다음 대사로 넘어가지 않는다(사용자 결정 2026-12-04). 전환 중 클릭은 받지 않는다.
        private void WaitClick(Action onDone)
        {
            inner.Clicked += Handle;

            void Handle()
            {
                inner.Clicked -= Handle;
                effects.SetUIHidden(false);
                onDone?.Invoke();
            }
        }

        private sealed class NoticeStage : IDialogueStageView, IDialogueLineObserver
        {
            private readonly IDialogueStageView inner;
            private readonly AcquisitionNoticeQueue notices;

            public NoticeStage(IDialogueStageView inner, AcquisitionNoticeQueue notices)
            {
                this.inner = inner;
                this.notices = notices;
            }

            public void OnLine(DialogueLineData line) => notices.OnLine(line);
            public void SetVisible(bool visible) => inner.SetVisible(visible);
            public void SetWindow(DialogueWindow window, bool emphasis) => inner.SetWindow(window, emphasis);
            public void SetBubble(string speakerName, string text) => inner.SetBubble(speakerName, text);
            public void SetVisibleCharacters(int count) => inner.SetVisibleCharacters(count);
            public void SetContinueMarker(bool shown) => inner.SetContinueMarker(shown);
            public void SetStanding(DialogueSide side, StandingState state) => inner.SetStanding(side, state);
        }
    }

    /// <summary>
    /// Hub 오프닝 진행(설계 141 §5.1·§5.2). 이벤트 진행자를 장소 Opening으로 하나 더 두고 노드 `Opening`을 확정·1회 이벤트로 실행한다 - 효과·무대 명령·선택 화면을
    /// 그대로 쓴다. 효과 결과는 결과 줄 대신 획득 안내 대기열로 보낸다. 새 게임의 오프닝 대기 중일 때만 시작하고, 끝나면 대기를 지워 같은 세션 Hub 재방문 때 반복하지 않는다.
    /// Unity를 모르는 순수 C# - Bootstrap 껍데기(OpeningCoordinator)가 화면·프레임을 넘긴다.
    /// </summary>
    public sealed class OpeningDirector
    {
        public const string Node = "Opening";
        public static readonly EventEntry Entry = new()
        {
            Id = Node, YarnNode = Node, Occurrence = EventOccurrence.Fixed, Repeat = EventRepeat.Once, Place = EventPlace.Opening,
        };

        private readonly EventEncounterDirector director;
        private readonly INewGameState state;
        private readonly IOpeningStageRouter openingRouter;
        private OpeningScreens screens;
        private bool running;

        public OpeningDirector(EventEncounterSources sources, INewGameState state, IOpeningStageRouter openingRouter)
        {
            this.state = state;
            this.openingRouter = openingRouter;
            sources.Place = EventPlace.Opening;
            sources.ResultSink = text => screens?.Notices.Add(text);
            director = new EventEncounterDirector(sources);
            director.Finished += finish => Finish(finish.Recorded);
        }

        public bool IsRunning => running;
        public event Action Completed;

        public void BindScreens(OpeningScreens newScreens)
        {
            screens = newScreens;
            director.BindScreens(newScreens);
        }

        public void Tick(float deltaSeconds) => director.Tick(deltaSeconds);

        public bool TryStart()
        {
            if (running || state == null || !state.OpeningPending || screens == null || !screens.IsAvailable) return false;
            openingRouter?.Enter(screens);
            running = true;
            if (director.TryBegin(Entry)) return true;
            running = false;
            openingRouter?.Exit(screens);
            return false;
        }

        // 중단(대본 미완료)은 대기를 남긴다 - 다음 Hub 로드에서 다시 시작한다.
        private void Finish(bool completed)
        {
            if (!running) return;
            running = false;
            openingRouter?.Exit(screens);
            if (!completed) return;
            if (screens != null && screens.IsAvailable)   // Play 종료 때는 화면이 먼저 파괴된다
            {
                screens.Notices.Flush();
                screens.SetVignette(OpeningVignette.Off);
            }
            state.ClearOpening();
            Completed?.Invoke();
        }
    }
}
