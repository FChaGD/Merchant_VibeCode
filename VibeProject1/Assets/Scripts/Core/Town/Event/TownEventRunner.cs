using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>시설 화면을 열기 전에 마을 이벤트를 먼저 요청하는 창구(설계 149 §3.2).</summary>
    public interface ITownEventRunner
    {
        /// <summary>진행 중(시설 진입 전 장막이 내려오는 동안 포함) - Hub 배선이 입력 차단 규칙의 조건으로 쓴다.</summary>
        IUIHideCondition RunningCondition { get; }

        /// <summary>
        /// 요청을 맡았으면 true - 이벤트가 끝나면 onDone이 한 번 온다(대본이 끊기면 오지 않고 오류 화면으로 끝난다, 설계 149 §3.6). 이미 진행 중이면 요청을 버리고 true(화면이 두 번 열리지 않게).
        /// 고를 이벤트나 화면이 없으면 false - 부른 쪽이 바로 시설 화면을 연다.
        /// </summary>
        bool TryRunFacility(string facilityId, Action onDone);

        /// <summary>
        /// 휴식 결과를 확인했을 때(설계 178 §3). 맡았으면 true - 장막을 바로 덮고 onCovered(화면 닫기)를 부른 뒤 대본을 시작한다. 없으면 false이고 onCovered도 부르지 않는다.
        /// 대본이 시작된 뒤 화면을 닫으면 숙소를 나가며 되돌리는 배경이 대본의 배경을 덮는다.
        /// </summary>
        bool TryRunAfterRest(Action onCovered);
    }

    /// <summary>Hub 배선이 이번 씬의 화면을 넣고 진입 이벤트를 요청한다(설계 149 §3.2).</summary>
    public interface ITownEventViewBinder
    {
        void BindScreens(OpeningScreens screens);
        bool TryRunEnter();
    }

    /// <summary>
    /// 마을 이벤트 실행 규칙(설계 149 §3). 휴식·도착처럼 이벤트 진행자를 장소 Town으로 하나 더 두고, 시점(Moment)이 맞는 행만 같은 선택기로 고른다.
    /// 시설 진입은 장막을 다 내린 뒤 이벤트 화면을 연다 - 이벤트 화면이 열리면 Hub 버튼이 즉시 숨겨져, 대본에서 페이드하면 버튼이 먼저 사라진다(사용자 결정 2026-12-12).
    /// 대본이 시작하지 못하거나 끝까지 가지 못하면 원인을 모아 오류 화면으로 게임을 끝낸다(사용자 결정 2026-12-12) - 넘어가면 해금·강제 휴식이 어긋난 채 남는다.
    /// 화면은 오프닝과 같은 묶음이고 효과 결과도 획득 안내로 보낸다. Unity를 모르는 순수 C# - Bootstrap 껍데기(TownEventCoordinator)가 화면·프레임을 넘긴다.
    /// </summary>
    public sealed class TownEventRunner : ITownEventRunner
    {
        private readonly EventEncounterSources sources;
        private readonly IOpeningStageRouter stageRouter;
        private readonly float curtainSeconds;
        private readonly IFatalErrorReporter fatal;   // 선택적 - 없으면 경고 후 원래 동작으로 넘어간다
        private readonly EventEncounterDirector director;
        private readonly UIHideToggle running = new();
        private readonly List<EventEntry> atMoment = new();
        private OpeningScreens screens;
        private Action pending;
        // 늦게 온 장막 완료 알림이 버려진 요청을 되살리지 않게 요청마다 바꾼다.
        private int request;
        private EventEntry current;      // 대본 실행 중인 이벤트
        private readonly DialogueErrorWatch errors = new();

        public const string NodeMissingCode = "TOWN-01";
        public const string StartRejectedCode = "TOWN-02";
        public const string StoppedCode = "TOWN-03";
        public const string StalledCode = "TOWN-04";

        public TownEventRunner(EventEncounterSources sources, IOpeningStageRouter stageRouter, float curtainSeconds, IFatalErrorReporter fatal = null)
        {
            this.fatal = fatal;
            this.sources = sources;
            this.stageRouter = stageRouter;
            this.curtainSeconds = curtainSeconds;
            sources.Place = EventPlace.Town;
            sources.ResultSink = text => screens?.Notices.Add(text);
            director = new EventEncounterDirector(sources);
            director.Finished += HandleFinished;
        }

        public bool IsRunning => running.IsActive;
        public IUIHideCondition RunningCondition => running;

        public void BindScreens(OpeningScreens newScreens)
        {
            screens = newScreens;
            director.BindScreens(newScreens);
        }

        public void Tick(float deltaSeconds)
        {
            director.Tick(deltaSeconds);
            if (errors.Tick(deltaSeconds, current == null || director.IsAwaitingPlayer)) Fail(current, StalledCode, "대본이 오류 뒤에 더 진행하지 않는다.");
        }

        /// <summary>이벤트 실행 중 대본 쪽에서 난 오류 - 끊겼을 때 원인으로 보인다.</summary>
        public void NoteScriptError(string message)
        {
            if (IsRunning) errors.Note(message);
        }

        public bool TryRunEnter()
        {
            if (IsRunning || !TryPick(TownEventMoments.Enter, out var entry)) return false;
            Start();
            return Begin(entry);
        }

        public bool TryRunFacility(string facilityId, Action onDone) => TryRunCovered(TownEventMoments.Facility(facilityId), curtainSeconds, null, onDone);

        public bool TryRunAfterRest(Action onCovered) => TryRunCovered(TownEventMoments.AfterRest, 0f, onCovered, null);

        private bool TryRunCovered(string moment, float seconds, Action onCovered, Action onDone)
        {
            if (IsRunning) return true;
            if (!TryPick(moment, out var entry)) return false;
            Start();
            pending = onDone;
            var mine = ++request;
            screens.SetCurtain(true, seconds, () =>
            {
                if (mine != request) return;
                onCovered?.Invoke();
                Begin(entry);
            });
            return true;
        }

        /// <summary>Hub 언로드 - 기록·완료 알림 없이 버린다. 다음에 조건이 맞으면 처음부터 다시 한다.</summary>
        public void Abort()
        {
            if (!IsRunning) return;
            pending = null;
            stageRouter?.Exit(screens);   // 남은 대본이 흘러가며 연출 명령을 내도 화면에 닿지 않게 먼저 뺀다
            director.Abort();
            Close();
        }

        private bool TryPick(string moment, out EventEntry entry)
        {
            entry = null;
            if (screens == null || !screens.IsAvailable) return false;
            atMoment.Clear();
            foreach (var e in sources.Content.EventsAt(EventPlace.Town)) if (e.Moment == moment) atMoment.Add(e);
            if (atMoment.Count == 0) return false;
            entry = RestEventSelector.PickFixed(atMoment, sources.History, sources.Conditions, sources.Context());
            return entry != null;
        }

        private bool Begin(EventEntry entry)
        {
            stageRouter?.Enter(screens);
            current = entry;
            if (director.TryBegin(entry)) return true;
            if (!sources.Runner.HasNode(entry.YarnNode)) Fail(entry, NodeMissingCode, $"대본 노드 '{entry.YarnNode}'를 찾을 수 없다(대본 컴파일 오류이거나 대본 실행기가 연결되지 않음).");
            else Fail(entry, StartRejectedCode, sources.Runner.IsRunning ? "다른 대본이 아직 실행 중이라 시작할 수 없다." : "이벤트 화면이나 대본 실행기가 시작을 거부했다.");
            return false;
        }

        private void Start()
        {
            errors.Reset();
            running.Set(true);
        }

        private void HandleFinished(EventFinish finish)
        {
            if (finish.Recorded) Complete();
            else if (screens != null && screens.IsAvailable) Fail(current, StoppedCode, "대본이 끝나기 전에 중단되었다.");
            else Abort();   // 화면이 사라진 것은 씬 정리·게임 종료다 - 오류가 아니다
        }

        // 입력 차단(running)은 풀지 않는다 - 오류 화면 뒤에서 게임이 이어지지 않게.
        private void Fail(EventEntry entry, string code, string reason)
        {
            current = null;
            var cause = errors.Explain(reason);
            if (fatal == null)
            {
                sources.Warn($"[{code}] 마을 이벤트 '{entry.Id}': {cause} - 오류 화면이 없어 원래 동작으로 넘어간다(Tools > Game > Build Bootstrap Scene).");
                director.Abort();
                Complete();
                return;
            }
            pending = null;
            stageRouter?.Exit(screens);
            director.Abort();
            fatal.Report(new FatalError(code, $"마을 이벤트 '{entry.Id}'(대본 노드 '{entry.YarnNode}')가 끊겼습니다.", cause));
        }

        private void Complete()
        {
            stageRouter?.Exit(screens);
            if (screens != null && screens.IsAvailable) screens.Notices.Flush();
            var done = pending;
            pending = null;
            Close();
            done?.Invoke();
        }

        private void Close()
        {
            request++;
            current = null;
            screens?.ResetStage();
            running.Set(false);
        }
    }
}
