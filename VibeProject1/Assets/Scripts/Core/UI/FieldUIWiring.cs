using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Core
{
    /// <summary>
    /// UIManager 산하 컴포넌트. Field 씬이 로드될 때 필요한 UI 배선만 담당한다 - Battle 도메인
    /// 인터페이스(IBattleController 등)를 아는 곳을 UIManager에서 이 클래스로 옮겨, 공통 UI 프레임워크가
    /// 특정 씬의 구체 도메인을 몰라도 되게 한다(DIP, Docs/Refactor/2026-08-26-공통.md 3단계 수정안).
    /// </summary>
    public class FieldUIWiring : MonoBehaviour, IContentSceneUIWiring, ISceneLoadingTaskSource
    {
        public ContentSceneId SceneId => ContentSceneId.Field;
        public ContentSceneId LoadingScene => ContentSceneId.Field;

        // 이번 Field 씬의 바닥 뷰 - 로딩 작업은 Bootstrap 초기화 때 한 번 등록되므로 실행할 때 이 값을 읽는다.
        private BattleBackgroundGridView battleFloorView;
        // 유닛 그림 준비(Docs/설계/172번 §8)도 같은 이유로 실행 시점의 값을 읽는다.
        private IFieldUIController battleViewHost;
        private IExpectedBattleUnitReader expectedUnits;

        // 첫 전투 시작 때 끊기지 않게 전투 화면을 미리 준비한다(Docs/설계/170번).
        public IEnumerable<ISceneLoadingTask> GetLoadingTasks()
        {
            yield return BattleViewLoadingTask.Create(() => battleFloorView,
                () => battleViewHost != null ? battleViewHost.CreateBattleViewPrewarmSteps(expectedUnits) : Array.Empty<Action>());
        }

        // 회수 적재 패널(plain C#, 설계 79번 §7)은 Field 로드마다 이번 씬의 화면 요소로 새로 만든다 - 저장소(Bootstrap 상주) 이벤트를
        // 구독하므로 이전 패널은 Dispose한다(HubUIWiring의 시설 화면과 같은 방식).
        private FieldCargoRecoveryPanel cargoRecoveryPanel;
        // 퀘스트 보상 정리(설계 107번 §8.3) - Bootstrap 상주 신호를 구독하므로 Field 언로드 때 해제한다 - 남겨 두면 Hub에서 난 보상 알림에
        // 파괴된 Field 화면을 열려고 한다(2026-10-27 검진 2).
        private FieldQuestRewardCleanup questRewardCleanup;
        private IFieldUIController questCleanupHost;
        // 획득 안내·게이지 강조 연결(설계 145 §5) - Bootstrap 상주 경로에 끼운 이번 씬 화면. Field 언로드 때 뺀다.
        private IAcquisitionNoticeBinder noticeBinder;
        private AcquisitionNoticeQueue boundNotices;
        private IGaugePulseBinder gaugePulseBinder;
        private IGaugePulseView boundGaugePulse;

        public void Wire(IDependencyResolver registrar, IUIManager uiManager, IPanelRegistrar panelRegistrar, IInventoryPopupRegistrar inventoryRegistrar)
        {
            // 이 씬의 SceneUIRoot를 여기서 한 번만 찾아 아래 3개 컴포넌트 전부에 넘긴다 - 예전엔
            // 각자 SceneManager.GetSceneByName부터 다시 조회했다(DRY, Docs/Refactor/2026-09-08_Hub.md
            // §3 수정 J).
            if (!SceneUIRootLocator.TryFind(SceneNames.Field, out var sceneUIRoot))
            {
                return;
            }

            var formationPanel = GetComponent<FieldFormationPanel>();
            if (formationPanel == null)
            {
                throw new InvalidOperationException($"{nameof(FieldUIWiring)}와 같은 GameObject에 {nameof(FieldFormationPanel)} 구현체가 없다.");
            }

            var fieldUIController = GetComponent<IFieldUIController>();
            if (fieldUIController == null)
            {
                throw new InvalidOperationException($"{nameof(FieldUIWiring)}와 같은 GameObject에 {nameof(IFieldUIController)} 구현체가 없다.");
            }

            var topButtons = GetComponent<IFieldTopButtons>();
            if (topButtons == null)
            {
                throw new InvalidOperationException($"{nameof(FieldUIWiring)}와 같은 GameObject에 {nameof(IFieldTopButtons)} 구현체가 없다.");
            }

            var tacticsPanel = GetComponent<ITacticsPanel>();
            if (tacticsPanel == null)
            {
                throw new InvalidOperationException($"{nameof(FieldUIWiring)}와 같은 GameObject에 {nameof(ITacticsPanel)} 구현체가 없다.");
            }

            // 상행 관리 데이터 시스템이 아직 없어 선택적으로 조회한다 - 등록되면 자동으로 연결된다.
            registrar.TryResolve<ICaravanRosterProvider>(out var caravanRosterProvider);
            registrar.TryResolve<IFormationRepository>(out var formationRepository);
            registrar.TryResolve<IUnitVisualReader>(out var unitVisualReader); // 정비창 그림(설계 130 검진 8번)
            registrar.TryResolve<IUnitConditionReader>(out var unitConditionRepository);
            registrar.TryResolve<ITacticsRepository>(out var tacticsRepository);
            registrar.TryResolve<ITripCurrentLocationRepository>(out var currentLocationRepository);
            registrar.TryResolve<ITripDestinationAssigner>(out var destinationAssigner);
            registrar.TryResolve<IFieldFormationActivityRepository>(out var fieldActivityRepository);
            registrar.TryResolve<ITripItinerary>(out var tripItinerary);
            registrar.TryResolve<IWorldMapReader>(out var worldMap);
            // 전투 정산·회수 적재(설계 79번 §5·§7) - 없으면 정산 없이 결과 팝업·마무리만 진행한다.
            registrar.TryResolve<IBattleAftermathApplier>(out var aftermathApplier);
            registrar.TryResolve<ITradeGoodsCargoSettlement>(out var cargoSettlement);
            // 회수 적재 중 Q 회전(설계 99번 §5.2) - 없으면 회전만 빠진다.
            registrar.TryResolve<IInputManager>(out var input);
            // 버리기 경고의 골드 상자 줄(설계 102번 §4.2).
            registrar.TryResolve<IGoldItemInfo>(out var goldItemInfo);
            registrar.TryResolve<ITradeGoodsInventoryRepository>(out var tradeGoodsInventory);

            var sessionState = registrar.Resolve<ISessionState>();
            var encounterManager = registrar.Resolve<IEncounterManager>();
            var battleController = registrar.Resolve<IBattleController>();
            var battleResultSource = registrar.Resolve<IBattleResultSource>();
            var defeatConsequenceSource = registrar.Resolve<IDefeatConsequenceSource>();
            var battleSimulationEvents = registrar.Resolve<IBattleSimulationEvents>();
            var gameManager = registrar.Resolve<IGameManager>();
            var sceneRevealSignal = registrar.Resolve<ISceneRevealSignal>();

            // Formation UI(정비창)는 Hub 전용이 아니다 - Field도 자신만의 화면 요소를 갖고 있어
            // (FieldUIInstaller 참고) 여기서도 다시 등록해야 "정비창 재호출"이 동작한다.
            formationPanel.RegisterFieldFormationUI(sceneUIRoot, caravanRosterProvider, formationRepository, unitConditionRepository, fieldActivityRepository, unitVisualReader, uiManager);
            panelRegistrar.RegisterPopupPanel(formationPanel);

            tacticsPanel.RegisterTacticsUI(sceneUIRoot, tacticsRepository, uiManager);
            panelRegistrar.RegisterPopupPanel(tacticsPanel);

            registrar.TryResolve<IQuestCargoWarnings>(out var questCargoWarnings); // 넘어가기 경고의 의뢰 화물 줄(설계 107번 §8.4)
            RegisterCargoRecovery(sceneUIRoot, panelRegistrar, tradeGoodsInventory, cargoSettlement, input, goldItemInfo, questCargoWarnings);

            // 대열 정리 모드(설계 79번 §8)는 정비창 패널이 구현한다 - 위에서 이미 확보한 같은 GameObject의 패널에서 꺼낸다.
            var repairMode = formationPanel.GetComponent<IFormationRepairMode>();

            // 상행 종료 처리(설계 81번 §6.4) - 의존성이 없으면 그 단계만 건너뛴다.
            registrar.TryResolve<IHiredCharacterRemover>(out var hiredCharacterRemover);
            registrar.TryResolve<IDeceasedCharacterRecorder>(out var deceasedRecorder);
            var tripEndProcessor = new TripEndProcessor(caravanRosterProvider, unitConditionRepository, formationRepository, hiredCharacterRemover, deceasedRecorder);

            // 궤주 날짜 정산(설계 93 §4.4) - 이동 중 날짜 진행은 FieldManager의 날짜 시계가 스스로 한다. 없으면(Bootstrap 미재빌드) 날짜 없이 진행한다.
            registrar.TryResolve<ITripDayRout>(out var dayRout);

            // 상행 정지 조율·계기 신호(설계 87번 §6) - FieldManager가 없으면(Bootstrap 미재빌드) 둘 다 null, 조율자들이 예전 동작으로 물러난다.
            var tripSignals = FieldTripSignals.Resolve(registrar);
            registrar.TryResolve<ICurrentLegDifficulty>(out var legDifficulty); // 구간 라벨 등급명 갱신(설계 89 §4.3)

            // 상행 시작·종료·도착 처리(Docs/Refactor/2026-10-26_씬전용.md C-1) - Field 로드마다 새로 만든다(구독 없음, 호출만).
            registrar.TryResolve<ITripArrivalSink>(out var arrivalSink); // 퀘스트 최종 도착 판정(설계 107번 §6.2) - 없으면 신호 없이 도착
            var lifecycle = new FieldTripLifecycle(tripSignals?.Milestones, tripEndProcessor, fieldActivityRepository, currentLocationRepository, destinationAssigner, arrivalSink);

            battleViewHost = fieldUIController;
            registrar.TryResolve(out expectedUnits);
            fieldUIController.RegisterFieldUI(sceneUIRoot, uiManager, sessionState, encounterManager, battleController, battleResultSource, defeatConsequenceSource, battleSimulationEvents, gameManager, sceneRevealSignal, lifecycle, currentLocationRepository, fieldActivityRepository, tripItinerary, worldMap, aftermathApplier, cargoSettlement, repairMode, cargoRecoveryPanel, dayRout, tripSignals, legDifficulty);
            BindQuestRewardCleanup(registrar, uiManager, fieldUIController, tripSignals);
            BindMovementViewHider(registrar, sceneUIRoot, fieldUIController.MovementViewRoot);
            BindTripDialogue(registrar, sceneUIRoot);
            BindPlayerTalkScreens(registrar, sceneUIRoot);
            BindEventEncounter(registrar, sceneUIRoot, uiManager, panelRegistrar, topButtons, formationPanel.GetComponent<IFormationViewOnlyMode>());
            BindCharacterIntro(registrar, sceneUIRoot);
            BindBattleFloor(registrar);

            // Hub↔Field 씬 전환 연출(SceneTransitionEffectController)이 다음 전환 때 슬라이드시킬 대상을
            // 등록한다. 예전엔 이동 뷰 루트만 등록해 전투 뷰/패널/결과 팝업이 전환 중 제자리에 남았다 - 이제
            // Field UI 전체를 감싸는 전환 루트를 등록한다(Docs/설계/38번 §10). 인스톨러 미실행으로 전환 루트가
            // 없으면 예전 동작(이동 뷰만)으로 물러난다.
            if (!sceneUIRoot.TryGetElement<RectTransform>(FieldUIElementIds.ContentRoot, out var transitionRoot))
            {
                Debug.LogWarning($"Field UI에서 '{FieldUIElementIds.ContentRoot}' 요소를 찾을 수 없어 이동 뷰만 씬 전환 대상으로 등록한다(Tools > Game > Build Field Scene 실행 필요).");
                transitionRoot = fieldUIController.MovementViewRoot;
            }
            registrar.Resolve<ISceneTransitionContentRootRegistry>().RegisterContentRoot(ContentSceneId.Field, transitionRoot);
        }

        // 모달 팝업 채널에 등록한다(정비창·방향성 지시와 같은 채널) - 결과 정리 단계가 UIManager.Open/Close로만 연다.
        // 의존성이나 화면 요소가 없으면(인스톨러 미실행) 등록하지 않는다 - ② 회수 적재 단계는 건너뛰고 회수 물품은 임시보관에 남는다.
        private void RegisterCargoRecovery(SceneUIRoot sceneUIRoot, IPanelRegistrar panelRegistrar, ITradeGoodsInventoryRepository inventory, ITradeGoodsCargoSettlement settlement, IInputManager input, IGoldItemInfo goldItemInfo, IQuestCargoWarnings questCargoWarnings)
        {
            cargoRecoveryPanel?.Dispose();
            cargoRecoveryPanel = null;

            if (inventory == null || settlement == null)
            {
                Debug.LogWarning($"회수 적재 패널에 필요한 {nameof(ITradeGoodsInventoryRepository)}/{nameof(ITradeGoodsCargoSettlement)}가 연결되어 있지 않아 등록하지 못했다 - 전투 후 회수 적재 단계를 건너뛴다(Tools > Game > Build Bootstrap Scene).");
                return;
            }

            cargoRecoveryPanel = FieldCargoRecoveryPanel.TryCreate(sceneUIRoot, panelRegistrar, inventory, settlement, input, goldItemInfo, questCargoWarnings);
            if (cargoRecoveryPanel == null)
            {
                Debug.LogWarning("회수 적재 패널 화면 요소가 없어 등록하지 못했다 - 전투 후 회수 적재 단계를 건너뛴다(Tools > Game > Build Field Scene).");
            }
        }

        // 퀘스트 보상 정리 화면(설계 107번 §8.3) - 회수 적재 패널을 그대로 쓴다. 퀘스트가 없으면(Bootstrap 미재빌드) 만들지 않는다.
        private void BindQuestRewardCleanup(IDependencyResolver registrar, IUIManager uiManager, IFieldUIController fieldUIController, FieldTripSignals tripSignals)
        {
            DisposeQuestRewardCleanup();
            questCleanupHost = fieldUIController;
            if (registrar.TryResolve<IQuestRewardCleanupSource>(out var source))
            {
                registrar.TryResolve<IEventEncounterStatus>(out var events);
                registrar.TryResolve<ITripMilestoneSource>(out var milestones);
                var panel = cargoRecoveryPanel;
                questRewardCleanup = new FieldQuestRewardCleanup(source, tripSignals?.Halt, events, uiManager, milestones,
                    onDone =>
                    {
                        if (panel == null) return false;
                        panel.ShowVia(uiManager, onDone);
                        return true;
                    });
            }
            fieldUIController.SetQuestRewardCleanup(questRewardCleanup);
            registrar.TryResolve<IArrivalEventRunner>(out var arrivalEvents); // 최종 도착 이벤트(설계 139 §3.2)
            fieldUIController.SetArrivalEventRunner(arrivalEvents);
            registrar.TryResolve<ITripDialogueInterrupt>(out var tripDialogue);
            fieldUIController.SetTripDialogueInterrupt(tripDialogue);
        }

        // 획득 안내·게이지 강조(설계 145 §5) - 경로는 Bootstrap 상주라 Field 로드마다 이번 씬 화면으로 바꿔 끼우고, 언로드 때 뺀다(다른 씬이 이미 자기 것을 끼웠으면 그대로 둔다).
        private void BindPlayerTalkScreens(IDependencyResolver registrar, SceneUIRoot sceneUIRoot)
        {
            UnbindPlayerTalkScreens();
            if (registrar.TryResolve(out noticeBinder))
            {
                if (sceneUIRoot.TryGetElement<AcquisitionNoticeView>(FieldDialogueUIElementIds.Notices, out var noticeView))
                {
                    boundNotices = new AcquisitionNoticeQueue(noticeView);
                    noticeBinder.Bind(boundNotices);
                }
                else Debug.LogWarning("획득 안내 패널이 없어 합류 안내가 표시되지 않는다(Tools > Game > Build Field Scene).");
            }
            if (registrar.TryResolve(out gaugePulseBinder))
            {
                if (sceneUIRoot.TryGetElement<ProgressGaugePulseView>(FieldUIElementIds.ProgressGauge, out var pulseView))
                {
                    boundGaugePulse = pulseView;
                    gaugePulseBinder.Bind(boundGaugePulse);
                }
                else Debug.LogWarning("이동 게이지 강조 요소가 없어 <<gauge_pulse>>는 무시된다(Tools > Game > Build Field Scene).");
            }
        }

        private void UnbindPlayerTalkScreens()
        {
            if (boundNotices != null) noticeBinder?.Unbind(boundNotices);
            if (boundGaugePulse != null) gaugePulseBinder?.Unbind(boundGaugePulse);
            boundNotices = null;
            boundGaugePulse = null;
        }

        // 상행 대화 화면(설계 88 §2 씬 연결) - 진행자는 Bootstrap 상주라 Field를 로드할 때마다 이번 씬의 화면으로 바꿔 끼운다.
        private static void BindTripDialogue(IDependencyResolver registrar, SceneUIRoot sceneUIRoot)
        {
            if (!registrar.TryResolve<ITripDialogueViewBinder>(out var binder)) return;
            var hasView = sceneUIRoot.TryGetElement(FieldDialogueUIElementIds.Root, out FieldDialogueView dialogueView);
            var hasManual = sceneUIRoot.TryGetElement(FieldDialogueUIElementIds.ManualTalk, out FieldManualTalkView manualTalkView);
            if (!hasView || !hasManual)
            {
                Debug.LogWarning("상행 대화 화면 요소가 없어 대화가 표시되지 않는다(Tools > Game > Build Field Scene).");
            }
            binder.BindViews(hasView ? dialogueView : null, hasManual ? manualTalkView : null);
        }

        // 이벤트 화면(설계 89 §6.3) - 진행자는 Bootstrap 상주라 Field를 로드할 때마다 이번 씬의 화면 묶음으로 바꿔 끼운다. 두 화면은 정비창과 같은 모달 묶음.
        // 회수 적재 패널(무역품 공간 부족 정리)은 위에서 이번 씬 것으로 만든 것을 넘긴다 - 없으면 넘친 무역품이 임시 보관에 남는다.
        private void BindEventEncounter(IDependencyResolver registrar, SceneUIRoot sceneUIRoot, IUIManager uiManager, IPanelRegistrar panelRegistrar, IFieldTopButtons fieldUIController, IFormationViewOnlyMode viewOnly)
        {
            if (!registrar.TryResolve<IEventEncounterViewBinder>(out var binder)) return;
            if (!FieldEventScreens.TryCreate(sceneUIRoot, uiManager, panelRegistrar, cargoRecoveryPanel, fieldUIController, viewOnly, formationButtonVisible: true, out var screens))
            {
                Debug.LogWarning("이벤트 화면 요소가 없어 이벤트가 발생하지 않는다(Tools > Game > Build Field Scene).");
            }
            binder.BindScreens(screens);
        }

        // 인물 등장 연출 화면(설계 140 §6) - 라우터는 Bootstrap 상주라 Field 로드마다 이번 씬의 화면으로 바꿔 끼운다. 언로드된 화면은 IsAvailable이 거짓이다.
        private static void BindCharacterIntro(IDependencyResolver registrar, SceneUIRoot sceneUIRoot)
        {
            if (!registrar.TryResolve<IDialogueIntroBinder>(out var binder)) return;
            if (!sceneUIRoot.TryGetElement<CharacterIntroView>(FieldUIElementIds.CharacterIntro, out var view))
            {
                Debug.LogWarning("등장 연출 화면 요소가 없다 - <<intro>>는 건너뛴다(Tools > Game > Build Field Scene).");
                binder.BindIntro(null);
                return;
            }
            registrar.TryResolve<IEncounterContentReader>(out var content);
            registrar.TryResolve<ICharacterCatalogReader>(out var catalog);
            view.Configure(content, new SpeakerDirectory(catalog, content).NameOf,
                registrar.TryResolve(out IMenuButtonVisibility menuButton) ? menuButton : null);
            binder.BindIntro(view);
        }

        // 전투 바닥 배치 맵 창구 연결(Docs/설계/120번 §5.2) - 바닥 뷰는 Field 씬 소속이라 로드마다 새로 연결한다. 매니저가 없으면(Bootstrap 미재빌드)
        // 뷰는 단일 그림 바닥으로 물러난다.
        private void BindBattleFloor(IDependencyResolver registrar)
        {
            var battleWorldRoot = FindFirstObjectByType<BattleWorldRoot>(FindObjectsInactive.Include);
            var floorView = battleWorldRoot != null ? battleWorldRoot.GetComponent<BattleBackgroundGridView>() : null;
            battleFloorView = floorView;
            if (floorView == null) return; // 없음 경고는 FieldUIController가 이미 낸다.
            registrar.TryResolve<IBattleFloorLayoutSource>(out var layoutSource);
            floorView.SetLayoutSource(layoutSource);
        }

        // 이벤트 중 이동 뷰 가림(설계 89 §13.2) - Hub와 같은 레이어 숨김 규칙 게이트에 규칙으로 등록한다(Docs/Refactor/2026-10-26_공통.md B-4).
        // Field 모달(정비창·전술·회수 적재·이벤트)이 열릴 때 숨기는 레이어는 없다(사용자 결정 2026-10-26 - 화면 현행 유지).
        // 게이트는 Hub와 공유하는 한 인스턴스라 조건이 없어도 빈 규칙표로 등록해 이전 씬 규칙을 지운다.
        private void BindMovementViewHider(IDependencyResolver registrar, SceneUIRoot sceneUIRoot, RectTransform movementViewRoot)
        {
            var gate = GetComponent<ILayerHideGate>();
            if (gate == null)
            {
                throw new InvalidOperationException($"{nameof(FieldUIWiring)}와 같은 GameObject에 {nameof(ILayerHideGate)} 구현체가 없다.");
            }

            var group = movementViewRoot != null ? movementViewRoot.GetComponent<CanvasGroup>() : null;
            if (movementViewRoot != null && group == null)
            {
                Debug.LogWarning("이동 뷰에 CanvasGroup이 없어 이벤트 중 가림이 동작하지 않는다(Tools > Game > Build Field Scene).");
            }

            var rules = new List<LayerHideRule>();
            if (group != null && registrar.TryResolve<IFieldUIHideReader>(out var reader))
            {
                // 이벤트 중 가림(E11, 설계 137 §6.6) - 대화 버튼·정비창·방향성 버튼은 이동 뷰 아래라 이 규칙으로 함께 가려진다.
                rules.Add(new LayerHideRule(UIHideConditions.From(reader), new[] { group }));
            }
            registrar.TryResolve<IUnlockReader>(out var unlocks);
            UnlockHideRules.Add(UnlockHideRules.Field, sceneUIRoot, unlocks, rules); // 기능 해금(설계 137 §6.5)
            gate.Register(rules);
        }

        private void DisposeQuestRewardCleanup()
        {
            questRewardCleanup?.Dispose();
            questRewardCleanup = null;
            questCleanupHost?.SetQuestRewardCleanup(null);
            questCleanupHost = null;
        }

        private void OnEnable() => SceneManager.sceneUnloaded += HandleSceneUnloaded;

        private void OnDisable() => SceneManager.sceneUnloaded -= HandleSceneUnloaded;

        private void HandleSceneUnloaded(Scene scene)
        {
            if (scene.name != SceneNames.Field) return;
            DisposeQuestRewardCleanup();
            UnbindPlayerTalkScreens();
        }

        private void OnDestroy()
        {
            cargoRecoveryPanel?.Dispose();
            DisposeQuestRewardCleanup();
            UnbindPlayerTalkScreens();
        }
    }
}
