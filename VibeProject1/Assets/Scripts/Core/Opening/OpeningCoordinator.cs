using UnityEngine;

namespace Game.Core
{
    /// <summary>Hub 배선이 오프닝 화면을 넣고 시작을 요청한다(설계 141 §5.1).</summary>
    public interface IOpeningBinder
    {
        void BindScreens(OpeningScreens screens);
        /// <summary>새 게임 오프닝 대기 중이면 시작한다.</summary>
        bool TryStart();
    }

    /// <summary>
    /// 오프닝 진행(OpeningDirector)을 Bootstrap 수명에 붙인다(설계 141 §5.2) - 의존성 조회·프레임 진행·화면 연결 해제만 맡는다. 휴식 이벤트 조율기와 같은 방식:
    /// 화면은 Hub 로드마다 바뀌고, 씬이 언로드되면 연결을 끊는다(중단된 오프닝은 대기가 남아 다음 Hub 로드에서 다시 시작).
    /// </summary>
    public class OpeningCoordinator : MonoBehaviour, IManagedComponent, IOpeningBinder
    {
        private OpeningDirector director;
        private OpeningScreens boundScreens;
        private IAcquisitionNoticeBinder noticeBinder;

        public void RegisterSelf(IDependencyRegistrar registrar) => registrar.Register<IOpeningBinder>(this);

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            director = null;
            registrar.TryResolve(out noticeBinder);   // 합류 안내 등 명령 문구를 오프닝 대기열로(설계 145 §5.2)
            if (boundScreens != null) noticeBinder?.Bind(boundScreens.Notices);
            registrar.TryResolve(out IEncounterContentReader content);
            registrar.TryResolve(out IEncounterHistoryReader history);
            registrar.TryResolve(out IEncounterHistoryWriter historyWriter);
            registrar.TryResolve(out IDialogueScriptRunner runner);
            registrar.TryResolve(out IEventEffectRouter router);
            registrar.TryResolve(out INewGameState state);
            if (content == null || history == null || historyWriter == null || runner == null || router == null || state == null)
            {
                Debug.LogWarning($"{nameof(OpeningCoordinator)}: 콘텐츠·이력·대사 실행기·효과 라우터·새 게임 상태 중 없는 것이 있어 오프닝이 실행되지 않는다(Tools > Game > Build Bootstrap Scene).");
                return;
            }

            registrar.TryResolve(out ICharacterCatalogReader catalog);
            var speakers = new SpeakerDirectory(catalog, content);
            registrar.TryResolve(out IPersonalItemInventoryRepository items);   // 오프닝 사물(쪽지·조형물)은 개인 물품
            registrar.TryResolve(out ICaravanAssetIconReader wagonIcons);
            director = new OpeningDirector(new EventEncounterSources
            {
                Content = content,
                History = history,
                HistoryWriter = historyWriter,
                Runner = runner,
                Router = router,
                StageRouter = registrar.TryResolve(out IDialogueStageRouter stage) ? stage : null,
                Services = EventEffectCommandHub.CreateBaseServices(registrar),
                NameOf = speakers.NameOf,
                PortraitKeyOf = speakers.PortraitKeyOf,
                SpriteOf = id => OpeningObjectSprites.Of(id, items, wagonIcons),
                Warn = message => Debug.LogWarning(message),
            }, state, registrar.TryResolve(out IOpeningStageRouter opening) ? opening : null);
            director.BindScreens(boundScreens);
        }

        public void BindScreens(OpeningScreens screens)
        {
            if (boundScreens != null) noticeBinder?.Unbind(boundScreens.Notices);
            boundScreens = screens;
            if (screens != null) noticeBinder?.Bind(screens.Notices);
            director?.BindScreens(screens);
        }

        public bool TryStart() => director != null && director.TryStart();

        private void Update()
        {
            if (director == null || boundScreens == null) return;
            if (!boundScreens.IsAvailable)
            {
                BindScreens(null);
                return;
            }
            director.Tick(GameTime.UnscaledDelta);
        }
    }
}
