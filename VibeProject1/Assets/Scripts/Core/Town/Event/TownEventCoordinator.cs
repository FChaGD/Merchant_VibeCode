using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 마을 이벤트 실행 규칙(TownEventRunner)을 Bootstrap 수명에 붙인다(설계 149 §3.2) - 의존성 조회·프레임 진행·Hub 언로드 정리만 맡는다(오프닝·휴식 조율기와 같은 방식).
    /// Hub가 다 드러나기 전에는 프레임을 넘기지 않는다 - 진입 이벤트는 배경이 한 번 바뀌어 보이지 않게 Hub 로드 때 시작하지만, 첫 대사는 씬 전환이 끝난 뒤에 나와야 한다.
    /// </summary>
    public class TownEventCoordinator : MonoBehaviour, IManagedComponent, ITownEventRunner, ITownEventViewBinder
    {
        // 시설 진입 전 장막이 내려오는 시간(148 14행).
        [SerializeField] private float facilityCurtainSeconds = 4f;

        private static readonly IUIHideCondition NeverRunning = new UIHideToggle();

        private TownEventRunner runner;
        private OpeningScreens boundScreens;
        private ISceneRevealSignal reveal;
        private bool revealed;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<ITownEventRunner>(this);
            registrar.Register<ITownEventViewBinder>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            runner = null;
            if (reveal != null) reveal.SceneRevealed -= HandleSceneRevealed;
            if (registrar.TryResolve(out reveal)) reveal.SceneRevealed += HandleSceneRevealed;

            registrar.TryResolve(out IEncounterContentReader content);
            registrar.TryResolve(out IEncounterHistoryReader history);
            registrar.TryResolve(out IEncounterHistoryWriter historyWriter);
            registrar.TryResolve(out IDialogueScriptRunner scripts);
            registrar.TryResolve(out IEventEffectRouter router);
            if (content == null || history == null || historyWriter == null || scripts == null || router == null)
            {
                Debug.LogWarning($"{nameof(TownEventCoordinator)}: 콘텐츠·이력·대사 실행기·효과 라우터 중 없는 것이 있어 마을 이벤트가 발생하지 않는다(Tools > Game > Build Bootstrap Scene).");
                return;
            }

            registrar.TryResolve(out ICharacterCatalogReader catalog);
            var speakers = new SpeakerDirectory(catalog, content);
            runner = new TownEventRunner(new EventEncounterSources
            {
                Content = content,
                History = history,
                HistoryWriter = historyWriter,
                Runner = scripts,
                Router = router,
                StageRouter = registrar.TryResolve(out IDialogueStageRouter stage) ? stage : null,
                Services = EventEffectCommandHub.CreateBaseServices(registrar),
                Context = new RestEncounterContextSource(registrar).Build,   // 마을에 머무는 동안의 문맥은 휴식과 같다
                NameOf = speakers.NameOf,
                PortraitKeyOf = speakers.PortraitKeyOf,
                Warn = message => Debug.LogWarning(message),
            }, registrar.TryResolve(out IOpeningStageRouter effects) ? effects : null, facilityCurtainSeconds, registrar.TryResolve(out IFatalErrorReporter fatal) ? fatal : null);
            runner.BindScreens(boundScreens);
        }

        public IUIHideCondition RunningCondition => runner != null ? runner.RunningCondition : NeverRunning;

        public void BindScreens(OpeningScreens screens)
        {
            // 이전 Hub에서 남은 실행이 있으면(언로드와 재로드가 한 프레임에 겹친 경우) 새 화면을 받기 전에 버린다.
            runner?.Abort();
            boundScreens = screens;
            revealed = false;
            runner?.BindScreens(screens);
        }

        public bool TryRunEnter() => runner != null && runner.TryRunEnter();

        public bool TryRunFacility(string facilityId, Action onDone) => runner != null && runner.TryRunFacility(facilityId, onDone);

        public bool TryRunAfterRest(Action onCovered) => runner != null && runner.TryRunAfterRest(onCovered);

        private void HandleSceneRevealed(ContentSceneId sceneId)
        {
            if (sceneId == ContentSceneId.Hub) revealed = true;
        }

        private void Update()
        {
            if (runner == null || boundScreens == null) return;
            if (!boundScreens.IsAvailable)
            {
                BindScreens(null);
                return;
            }
            if (revealed) runner.Tick(GameTime.UnscaledDelta);
        }

        private void OnEnable() => Application.logMessageReceived += HandleLog;
        private void OnDisable() => Application.logMessageReceived -= HandleLog;

        // Yarn은 대본 오류를 부른 쪽에 돌려주지 않고 로그로만 남긴다 - 끊긴 원인을 오류 화면에 적으려면 여기서 받아야 한다.
        private void HandleLog(string message, string stackTrace, LogType type)
        {
            if (DialogueErrorWatch.IsScriptError(stackTrace, type)) runner?.NoteScriptError(message);
        }

        private void OnDestroy()
        {
            if (reveal != null) reveal.SceneRevealed -= HandleSceneRevealed;
        }
    }
}
