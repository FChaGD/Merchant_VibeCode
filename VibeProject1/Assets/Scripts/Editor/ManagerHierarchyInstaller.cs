using System.Collections.Generic;
using System.Linq;
using TMPro;
using Game.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 매니저 하이어라키(DependencyManager, SceneLoader, 배치 UI 팔레트용 임시 로스터 제공자 포함)를
    /// 코드로 생성/동기화한다. 씬 YAML 수작업 편집 대신 이 도구로 재현 가능하게 만든다. 이미 존재하는
    /// 오브젝트는 재사용하며 DependencyManager의 managedComponents 목록만 항상 최신 상태로 재동기화한다.
    /// 조립 로직은 도메인별 Build/Wire 메서드로 나뉘어 있다 - 예전엔 전부 BuildManagerHierarchy() 하나에
    /// 인라인으로 들어있어 "책임성 분산 + 비직관적 구조"로 지적됐다(리팩토링 점검 2026-09-08 §2-2).
    /// </summary>
    public static class ManagerHierarchyInstaller
    {
        private const string RootName = "Managers";

        // 저장소 8개(BuildUIManagerDataRepositories)의 GameObject 이름 - 재실행 시 root에 남은 옛
        // 위치(과거엔 평면으로 root 밑에 있었다)의 동명 오브젝트를 정리하는 데도 재사용한다.
        private static readonly string[] DataRepositoryNames =
        {
            nameof(PlaceholderCaravanRosterProvider),
            nameof(InMemoryFormationRepository),
            nameof(InMemoryUnitConditionRepository),
            nameof(InMemoryTacticsRepository),
            nameof(TripPlanSummaryProvider),
            nameof(InMemoryTripCurrentLocationRepository),
            nameof(TripDestinationAssigner),
            nameof(WorldMapProvider),
            nameof(RoadDifficultyState),
            nameof(TripItineraryState),
            nameof(InMemoryFieldFormationActivityRepository),
            nameof(InMemoryPlayerCurrencyWallet),
            nameof(PlaceholderTradeGoodsInventoryRepository),
            nameof(PlaceholderEquipmentInventoryRepository),
            nameof(PlaceholderConsumableInventoryRepository),
            nameof(PlaceholderPersonalItemInventoryRepository),
            nameof(InMemoryTownStockRepository),
            nameof(TownShopStockProvider),
            nameof(CharacterCatalogProvider),
            nameof(PlaceholderMercenaryCandidateProvider),
            nameof(InMemoryDeceasedCharacterRepository),
            nameof(CaravanAssetCatalogProvider),
            nameof(CaravanAssetCandidateProvider),
            nameof(TownScaleFacilityAvailabilityProvider),
        };

        // 마을 규모 제공자로 교체되며 삭제된 임시 제공자(Docs/설계/58번 §5.4). 클래스가 없어 nameof를 못 쓴다.
        private const string RemovedPlaceholderTownFacilityProviderName = "PlaceholderTownFacilityAvailabilityProvider";
        // 상행 계획 기반 요약(TripPlanSummaryProvider)으로 교체되며 삭제된 임시 제공자(Docs/설계/76번 §7.1).
        private const string RemovedPlaceholderTripInfoProviderName = "PlaceholderTripInfoProvider";
        // 마을 재고 시스템으로 교체되며 삭제된 임시 제공자(Docs/설계/81번 §3.5). 클래스가 없어 nameof를 못 쓴다.
        private const string RemovedPlaceholderTownShopStockProviderName = "PlaceholderTownShopStockProvider";
        private const string RemovedPlaceholderCaravanAssetCandidateProviderName = "PlaceholderCaravanAssetCandidateProvider";
        // 실제 숙소 휴식·마구간 매각 서비스로 교체되며 삭제된 임시 구현(Docs/설계/104번 §5·105번 §4).
        private const string RemovedPlaceholderInnRestServiceName = "PlaceholderInnRestService";
        private const string RemovedPlaceholderCaravanAssetSaleServiceName = "PlaceholderCaravanAssetSaleService";
        // 실제 퀘스트 게시판으로 교체되며 삭제된 임시 구현(Docs/설계/107번 §11.3).
        private const string RemovedPlaceholderGuildQuestBoardName = "PlaceholderGuildQuestBoard";

        [MenuItem("Tools/Game/Build Bootstrap Scene")]
        public static void BuildManagerHierarchy()
        {
            var root = EditorUIBuilder.GetOrCreateSceneRoot(EditorSceneManager.GetActiveScene(), RootName);

            var (dependencyManager, gameManager, inputManager, uiManager, sceneTransitionEffectController, battleManager, aiManager, encounterManager)
                = BuildCoreManagers(root);

            var sceneLoader = WireGameManagerDependents(gameManager);
            // 씬 로딩 절차 조율자(Docs/설계/67번 §4.5) - 준비 작업 등록(UIManager)·진행 보고(SceneLoader)·연출이 모두 DI로 찾는다.
            var sceneLoadingCoordinator = EditorUIBuilder.GetOrCreateManager<SceneLoadingCoordinator>(root.transform, nameof(SceneLoadingCoordinator));
            // 게임 날짜(Docs/설계/85번 §3.1) - 다른 매니저에 의존하지 않아 배열 위치는 무관하다.
            var dateManager = EditorUIBuilder.GetOrCreateManager<DateManager>(root.transform, nameof(DateManager));
            // 전투 바닥 배치 맵(Docs/설계/120번 §3) - Field 로딩 작업을 스스로 등록하고, 바닥 세트 자산을 참조한다.
            var battleFloorMapManager = EditorUIBuilder.GetOrCreateManager<BattleFloorMapManager>(root.transform, nameof(BattleFloorMapManager));
            WireBattleFloorSet(battleFloorMapManager);
            WireBattleManagerDependents(battleManager);
            // 상행 중 조율 요소(Docs/설계/87번 §6) - 정지 조율·판정 시계·계기 신호는 FieldManager 하위라 전역 DI 대상이 아니다.
            var fieldManager = EditorUIBuilder.GetOrCreateManager<FieldManager>(root.transform, nameof(FieldManager));
            EditorUIBuilder.GetOrAddComponent<TripHaltCoordinator>(fieldManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<TripCheckClock>(fieldManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<TripDayClock>(fieldManager.gameObject); // 상행 이동 초로 날짜 진행(설계 93 §4.3)
            EditorUIBuilder.GetOrAddComponent<TripMilestoneSignal>(fieldManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<TripDialogueCoordinator>(fieldManager.gameObject); // 상행 대화 진행자(설계 88 §2)
            EditorUIBuilder.GetOrAddComponent<EventEncounterCoordinator>(fieldManager.gameObject); // 이벤트 진행자(설계 89 §3)
            EditorUIBuilder.GetOrAddComponent<FieldUIHideCoordinator>(fieldManager.gameObject); // 이벤트 중 Field UI 가림(설계 89 §13)
            WireUIManagerPanels(uiManager);
            var dataRepositories = BuildUIManagerDataRepositories(root, uiManager);
            var dialogueScriptRunner = WireDialogueRunner(root);
            // 효과 명령 라우터(설계 109 §5.1) - 상행·휴식 이벤트가 같은 Yarn 명령을 쓰도록 등록을 한 곳에서 한 번만 한다.
            var eventEffectCommandHub = EditorUIBuilder.GetOrCreateManager<EventEffectCommandHub>(root.transform, nameof(EventEffectCommandHub));

            // 전투 디버그 기즈모(포위망/방진선/이동 목적지)는 여기서 설치하지 않는다 - "게임 빌드"와
            // "디버그 도구 켜고 끄기"는 다른 관심사라 DebugBootstrapReentryGuard와 같은 자리
            // (Tools/Game/Debug/, BattleGizmoInstaller.cs)에서 별도 Install/Remove 메뉴로 관리한다.

            var coreManagers = new MonoBehaviour[]
            {
                sceneLoadingCoordinator,
                gameManager,
                inputManager,
                uiManager,
                // uiManager 바로 뒤에 둔다 - 둘 다 ISceneLoader.OnSceneLoaded를 구독하는데, 새 씬의
                // Wire(...)가 먼저 끝난 뒤에야 이 컨트롤러가 커튼을 페이드 아웃해야 한다. 구독 순서는
                // ResolveDependencies 호출 순서(=이 배열 순서)를 따르므로, 이 순서를 바꾸면 안 된다
                // (Docs/설계/10-2026-08-26-씬전환_연출_아키텍처.md §6/§10).
                sceneTransitionEffectController,
                battleManager,
                aiManager,
                // 전투 판정이 판정 시계 신호를 구독한다 - 2단계 초기화라 순서와 무관하지만 읽는 순서를 맞춘다.
                fieldManager,
                encounterManager,
                dateManager,
                sceneLoader,
                battleFloorMapManager,
            };

            // dataRepositories(저장소 8개)는 서로 순서 의존성이 없다(가독성 목적으로만 원래 순서
            // 유지 - RegisterSelf 전부 끝난 뒤 ResolveDependencies를 호출하는 2단계 구조라 실제
            // 순서 의존성은 없다) - coreManagers와 분리된 배열로 두어 "순서에 민감한 부분"과
            // "무관한 부분"의 경계를 코드 구조 자체로 드러낸다.
            var menuButton = MenuButtonUIBuilder.Build(root.transform);
            MenuScreenUIBuilder.Build(menuButton, uiManager);
            var fatalError = FatalErrorUIBuilder.Build(root.transform); // 계속할 수 없는 오류 화면(설계 149 §3.6)
            SyncManagedComponents(dependencyManager, coreManagers.Concat(dataRepositories).Append(dialogueScriptRunner).Append(eventEffectCommandHub).Append(menuButton).Append(fatalError).ToArray());

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("매니저 하이어라키 생성/동기화 완료. 씬을 저장(Ctrl+S)해야 변경사항이 파일에 반영된다.");
        }

        private static (DependencyManager dependencyManager, GameManager gameManager, InputManager inputManager,
            UIManager uiManager, SceneTransitionEffectController sceneTransitionEffectController,
            BattleManager battleManager, AIManager aiManager, EncounterManager encounterManager) BuildCoreManagers(GameObject root)
        {
            // 한때 Bootstrap에 EventSystem을 영속시켜봤으나 콘텐츠 씬(Hub/Field)의 그리드 드래그가
            // 깨지는 회귀가 있어 되돌렸다 - 콘텐츠 씬마다 자기 EventSystem을 갖는 원래 구조로 복귀
            // (EditorUIBuilder.EnsureSceneEventSystem/SceneLoader 참고). 이전에 여기 만들어졌을 수 있는
            // 잔재를 정리한다(재실행 안전성).
            EditorUIBuilder.DestroyChildIfExists(root.transform, "EventSystem");

            // 리팩토링 과정에서 컴포넌트 스크립트 파일 자체를 지운 적이 있다(예: BattleResultEvaluator) -
            // 씬에 이미 저장돼 있던 해당 컴포넌트 참조는 삭제된 타입이라 GetComponent<T>()로 찾아
            // 제거할 방법이 없다("Missing Script" 경고로 남는다). 재실행할 때마다 이 하이어라키 전체를
            // 훑어 없어진 스크립트 참조를 걷어낸다.
            EditorUIBuilder.RemoveMissingScriptsRecursively(root.transform);

            var dependencyManager = EditorUIBuilder.GetOrCreateManager<DependencyManager>(root.transform, nameof(DependencyManager));
            var gameManager = EditorUIBuilder.GetOrCreateManager<GameManager>(root.transform, nameof(GameManager));
            var inputManager = EditorUIBuilder.GetOrCreateManager<InputManager>(root.transform, nameof(InputManager));
            // InputManager 산하 컴포넌트 - 전역 DI 대상이 아니라 InputManager가 Awake에서 GetComponent로 조회한다.
            EditorUIBuilder.GetOrAddComponent<GameInputActionSource>(inputManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<TextInputFocusGuard>(inputManager.gameObject);
            var uiManager = EditorUIBuilder.GetOrCreateManager<UIManager>(root.transform, nameof(UIManager));
            var sceneTransitionEffectController = EditorUIBuilder.GetOrCreateManager<SceneTransitionEffectController>(root.transform, nameof(SceneTransitionEffectController));
            EnsureSceneTransitionCurtain(root.transform, sceneTransitionEffectController);
            var battleManager = EditorUIBuilder.GetOrCreateManager<BattleManager>(root.transform, nameof(BattleManager));
            var aiManager = EditorUIBuilder.GetOrCreateManager<AIManager>(root.transform, nameof(AIManager));
            var encounterManager = EditorUIBuilder.GetOrCreateManager<EncounterManager>(root.transform, nameof(EncounterManager));

            return (dependencyManager, gameManager, inputManager, uiManager, sceneTransitionEffectController, battleManager, aiManager, encounterManager);
        }

        // SceneLoader는 GameManager와 같은 GameObject에 부착하되, 자체적으로 DI에 등록되는 독립된
        // 관리 대상이므로 반환해 managedComponents 동기화 목록에도 포함시킨다. SessionStateTracker는
        // GameManager 산하 컴포넌트라 전역 DI 대상이 아니다(GameManager가 RegisterSelf에서 직접
        // 조회해 ISessionState/ISessionPauseControl로 등록) - 그래서 반환하지 않는다.
        private static void WireBattleFloorSet(BattleFloorMapManager manager)
        {
            var so = new SerializedObject(manager);
            so.FindProperty("floorSet").objectReferenceValue = EditorBattleFloorSetBuilder.EnsureAsset();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SceneLoader WireGameManagerDependents(GameManager gameManager)
        {
            var sceneLoader = EditorUIBuilder.GetOrAddComponent<SceneLoader>(gameManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<SessionStateTracker>(gameManager.gameObject);
            return sceneLoader;
        }

        // LiveBattleSimulationRule/PlaceholderDefeatConsequenceRule도 BattleManager 산하 컴포넌트라
        // 전역 DI 대상이 아니다(BattleManager가 GetComponent<IBattleResultRule>()/
        // GetComponent<IDefeatConsequenceRule>()로 직접 조회) - 그래서 반환값이 없다.
        private static void WireBattleManagerDependents(BattleManager battleManager)
        {
            var liveBattleSimulationRule = EditorUIBuilder.GetOrAddComponent<LiveBattleSimulationRule>(battleManager.gameObject);
            EditorTableWiring.WireBattleStatTables(liveBattleSimulationRule);
            // 유닛 그림·대체 도형은 UnitVisualCatalogProvider가 등록한 조회 서비스를 BattleManager가 주입한다(설계 130 검진 8번).
            EditorUIBuilder.GetOrAddComponent<PlaceholderDefeatConsequenceRule>(battleManager.gameObject);
        }

        // HubUIController/HubFormationPanel/FieldFormationPanel/TripPanel/TacticsPanel/FieldUIController/
        // HubUIWiring/FieldUIWiring은 전역 매니저가 아니라 UIManager 산하 컴포넌트이므로 같은
        // GameObject에 부착한다. UIManager가 GetComponents<IContentSceneUIWiring>()로 Wiring류를
        // 스스로 수집하므로 여기선 부착만 하면 된다.
        // 재화 HUD 금액 글자색(기획 82번 D4 의미 유지)을 양피지 패널(기획 117번) 기준으로 맞춘다 - 기본값(흰·밝은 노랑)은
        // 어두운 반투명 배경 기준이라 밝은 바탕에서 읽히지 않는다. 직렬화 값이라 코드 기본값만 바꿔서는 기존 씬에 반영되지 않는다.
        private static void ApplyCurrencyHudTextColors(PlayerCurrencyHudController hud)
        {
            var so = new SerializedObject(hud);
            so.FindProperty("normalColor").colorValue = UIArtAssets.TextOnParchment;
            so.FindProperty("personalExcessColor").colorValue = UIArtAssets.WarningOnParchment;
            so.FindProperty("overCapacityColor").colorValue = UIArtAssets.DangerOnParchment;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireUIManagerPanels(UIManager uiManager)
        {
            // HubFormationPanel/FieldFormationPanel(구 FormationPanel, Docs/설계/25번 §2.3 Hub/Field
            // 분리) 등으로 이름이 바뀌며 남은 옛 컴포넌트 슬롯을 정리한다 - 스크립트가 삭제됐어도
            // GameObject엔 "Missing Script" 슬롯이 남아있을 수 있다.
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(uiManager.gameObject);

            EditorUIBuilder.GetOrAddComponent<HubUIController>(uiManager.gameObject);
            var currencyHud = EditorUIBuilder.GetOrAddComponent<PlayerCurrencyHudController>(uiManager.gameObject);
            ApplyCurrencyHudTextColors(currencyHud);
            // 툴팁 표시 관리(설계 100번 §4.1) - TripPanel 등 UIManager 하위 사용처가 GetComponent로 조회한다.
            EditorUIBuilder.GetOrAddComponent<UITooltipController>(uiManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<GameDateHudController>(uiManager.gameObject);
            // 모달 팝업 동안 depth/상시 레이어를 숨기는 팝업 축 게이트(Docs/설계/38번 §6).
            EditorUIBuilder.GetOrAddComponent<LayerHideGate>(uiManager.gameObject);

            // 인벤토리 팝업 4종의 동시 중첩 오픈을 담당하는 형제 컴포넌트(Docs/설계/32번 §5) -
            // PanelNavigationStack과 별개로 동작해야 해서 panelsById가 아니라 이쪽에 등록된다.
            EditorUIBuilder.GetOrAddComponent<InventoryPopupCoordinator>(uiManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<HubFormationPanel>(uiManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<FieldFormationPanel>(uiManager.gameObject);
            WireTripMapPrefabs(EditorUIBuilder.GetOrAddComponent<TripPanel>(uiManager.gameObject));
            WireScenarioMovePanel(EditorUIBuilder.GetOrAddComponent<ScenarioMovePanel>(uiManager.gameObject)); // '이동' 창(설계 138 §4.2)
            var tacticsPanel = EditorUIBuilder.GetOrAddComponent<TacticsPanel>(uiManager.gameObject);
            EditorTableWiring.WirePartyPolicyCatalog(tacticsPanel);
            EditorTableWiring.WireRoleGroupCatalog(tacticsPanel);
            EditorTableWiring.WireTacticsStringTables(tacticsPanel);

            // 전투 뷰 유닛 프리팹은 EditorUIBuilder(공용 조립 로직)가 자산으로 만들어 두고, 여기
            // (Bootstrap 담당)서는 그 자산을 FieldUIController 필드에 연결만 한다.
            var fieldUIController = EditorUIBuilder.GetOrAddComponent<FieldUIController>(uiManager.gameObject);
            WireFieldBattleViewPrefabs(fieldUIController);

            EditorUIBuilder.GetOrAddComponent<HubUIWiring>(uiManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<FieldUIWiring>(uiManager.gameObject);
            EditorUIBuilder.GetOrAddComponent<OpeningSceneWiring>(uiManager.gameObject);
        }

        // 상행 관리/전투 데이터 시스템이 아직 없어(Placeholder 패턴), 그 자리를 메우는 임시/인메모리
        // 저장소 8개를 UIManager 산하 자식으로 생성한다. 실제 주 소비자가 전부 UIManager 산하 UI
        // (팔레트/패널)라는 게 각 클래스 최초 도입 주석에 명시돼 있어(BattleManager는 전투 판정 시점
        // 읽기만 하는 2차 소비자) 여기로 옮겼다 - 예전엔 root(Managers) 바로 밑에 매니저들과 동급으로
        // 평면 나열돼 있어 "누구 소관인지 알 수 없는 구조"로 지적됐다(리팩토링 점검 2026-09-08).
        private static MonoBehaviour[] BuildUIManagerDataRepositories(GameObject root, UIManager uiManager)
        {
            // 재실행 안전성: GetOrCreateManager는 이름 기준으로 부모의 "직계 자식"만 찾는다. 옛 씬(저장소가
            // root 평면에 있는 상태)에서 재실행하면 uiManager 밑에서는 못 찾아 새로 만들어버려 root에
            // 중복이 남는다 - 새로 만들기 전에 root에 남은 동명 오브젝트를 먼저 지운다.
            foreach (var name in DataRepositoryNames)
            {
                EditorUIBuilder.DestroyChildIfExists(root.transform, name);
            }

            // 배치 UI의 "적용" 버튼이 반영할 대상 - 현재 플레이 세션 동안만 유지되는 인메모리 저장소.
            var placeholderRosterProvider = EditorUIBuilder.GetOrCreateManager<PlaceholderCaravanRosterProvider>(uiManager.transform, nameof(PlaceholderCaravanRosterProvider));

            // 유닛 시각 정의 라이브러리를 참조하는 유일한 컴포넌트(설계 130 검진 8번) - 로스터 아이콘·전투 그림·정비창이 DI로 같은 조회 서비스를 쓴다.
            var unitVisualCatalogProvider = EditorUIBuilder.GetOrCreateManager<UnitVisualCatalogProvider>(uiManager.transform, nameof(UnitVisualCatalogProvider));
            WireUnitVisualCatalog(unitVisualCatalogProvider);

            var formationRepository = EditorUIBuilder.GetOrCreateManager<InMemoryFormationRepository>(uiManager.transform, nameof(InMemoryFormationRepository));

            // 상행 동안 보유 유닛 HP/사망 상태를 저장하는 대상(설계 15번) - formationRepository와 같은
            // 성격의 인메모리 저장소.
            var unitConditionRepository = EditorUIBuilder.GetOrCreateManager<InMemoryUnitConditionRepository>(uiManager.transform, nameof(InMemoryUnitConditionRepository));
            EditorTableWiring.WireCharacterStatsTable(unitConditionRepository);

            // HP 회복(설계 147 §5) - 전투 결과·5초 회복 신호·상행 종료·숙소 하루를 받아 저장소에 기록한다. 숙소 회복 연결 지점(IRestDayRecovery)의 구현체.
            // 스탯 테이블은 저장소만 든다(자기 회복 능력도 저장소가 조회).
            var characterRecoveryManager = EditorUIBuilder.GetOrCreateManager<CharacterRecoveryManager>(uiManager.transform, nameof(CharacterRecoveryManager));

            // 캐릭터 사망 가능 여부(기획 156 §3.4) - 시작값은 캐릭터 카탈로그, 대본이 바꾼 값만 보관한다.
            var characterMortalityManager = EditorUIBuilder.GetOrCreateManager<CharacterMortalityManager>(uiManager.transform, nameof(CharacterMortalityManager));

            // 방향성 지시 UI(TacticsPanel)가 반영할 대상 - 배치와 같은 성격의 인메모리 저장소.
            var tacticsRepository = EditorUIBuilder.GetOrCreateManager<InMemoryTacticsRepository>(uiManager.transform, nameof(InMemoryTacticsRepository));
            EditorTableWiring.WirePartyPolicyCatalog(tacticsRepository);
            EditorTableWiring.WireRoleGroupCatalog(tacticsRepository);

            // 상행정보 패널 요약 - 현재 위치 → 도착지 구간 계획에서 문구를 만든다(Docs/설계/76번 §7.1).
            EditorUIBuilder.DestroyChildIfExists(uiManager.transform, RemovedPlaceholderTripInfoProviderName);
            var tripPlanSummaryProvider = EditorUIBuilder.GetOrCreateManager<TripPlanSummaryProvider>(uiManager.transform, nameof(TripPlanSummaryProvider));

            // "현재 위치"/도착지 지정(기획 16번, 설계 21번) - formationRepository와 같은 성격의 인메모리
            // 저장소.
            var tripCurrentLocationRepository = EditorUIBuilder.GetOrCreateManager<InMemoryTripCurrentLocationRepository>(uiManager.transform, nameof(InMemoryTripCurrentLocationRepository));
            var tripDestinationAssigner = EditorUIBuilder.GetOrCreateManager<TripDestinationAssigner>(uiManager.transform, nameof(TripDestinationAssigner));

            // 월드 지도(지역·도시·관문·도로, Docs/설계/69번 §4.3) - 지도 표시·도착지 도달 판정·디버그 편집이 DI로 찾는다.
            var worldMapProvider = EditorUIBuilder.GetOrCreateManager<WorldMapProvider>(uiManager.transform, nameof(WorldMapProvider));
            WireWorldMapTables(worldMapProvider);

            // 도로 난이도 현재값과 상행 여정(구간 계획·인카운터 빈도, Docs/설계/76번 §4.4·§5). 이동 수치는 여정 상태의 인스펙터 값이다.
            var roadDifficultyState = EditorUIBuilder.GetOrCreateManager<RoadDifficultyState>(uiManager.transform, nameof(RoadDifficultyState));
            var tripItineraryState = EditorUIBuilder.GetOrCreateManager<TripItineraryState>(uiManager.transform, nameof(TripItineraryState));

            // 상행 중(Field) 정비창 배치/이동 소요시간 진행 상태(기획 20번, 설계 25번) - formationRepository와
            // 같은 성격의 인메모리 저장소.
            var fieldFormationActivityRepository = EditorUIBuilder.GetOrCreateManager<InMemoryFieldFormationActivityRepository>(uiManager.transform, nameof(InMemoryFieldFormationActivityRepository));

            // 재화 지갑(기획 23/26번, 설계 29번) - 기본 소지 재화만 관리, formationRepository와 같은
            // 성격의 인메모리 저장소.
            var playerCurrencyWallet = EditorUIBuilder.GetOrCreateManager<InMemoryPlayerCurrencyWallet>(uiManager.transform, nameof(InMemoryPlayerCurrencyWallet));

            // 마을별 시설 제공 여부(Docs/설계/37번 §5.1)를 마을 규모로 판정한다(기획 57번, 설계 58번 §5). 규모 목록·시설 최소 규모는
            // 인스펙터 값이고, 마을별 규모는 도시 테이블에서 온다.
            EditorUIBuilder.DestroyChildIfExists(uiManager.transform, RemovedPlaceholderTownFacilityProviderName);
            var townFacilityAvailabilityProvider = EditorUIBuilder.GetOrCreateManager<TownScaleFacilityAvailabilityProvider>(uiManager.transform, nameof(TownScaleFacilityAvailabilityProvider));
            SyncTownScaleSettings(townFacilityAvailabilityProvider);

            // 인벤토리 카테고리 4종(기획 25/31번, 설계 32번) - 장비/소모품/개인물품은 고정 크기,
            // 교역품/전리품은 ResolveDependencies 시점에 마차 재고 수로 그리드 크기를 계산한다
            // (placeholderRosterProvider보다 ResolveDependencies 호출이 늦어도 되므로 순서 무관 -
            // 실제 순서 의존성은 없다는 이 메서드 상단 주석과 동일).
            var tradeGoodsInventoryRepository = EditorUIBuilder.GetOrCreateManager<PlaceholderTradeGoodsInventoryRepository>(uiManager.transform, nameof(PlaceholderTradeGoodsInventoryRepository));
            var equipmentInventoryRepository = EditorUIBuilder.GetOrCreateManager<PlaceholderEquipmentInventoryRepository>(uiManager.transform, nameof(PlaceholderEquipmentInventoryRepository));
            var consumableInventoryRepository = EditorUIBuilder.GetOrCreateManager<PlaceholderConsumableInventoryRepository>(uiManager.transform, nameof(PlaceholderConsumableInventoryRepository));
            var personalItemInventoryRepository = EditorUIBuilder.GetOrCreateManager<PlaceholderPersonalItemInventoryRepository>(uiManager.transform, nameof(PlaceholderPersonalItemInventoryRepository));

            // 아이템 카테고리 4종의 테이블 자산 배선(Docs/설계/35번 §8) - characterStatsTable 배선과
            // 같은 패턴(SerializedObject로 [SerializeField] 참조를 채움).
            WireItemCatalog(tradeGoodsInventoryRepository, TableAssetPaths.TradeGoodsItemTable, TableAssetPaths.TradeGoodsItemStrings);
            WireItemCatalog(equipmentInventoryRepository, TableAssetPaths.EquipmentItemTable, TableAssetPaths.EquipmentItemStrings);
            WireItemCatalog(consumableInventoryRepository, TableAssetPaths.ConsumableItemTable, TableAssetPaths.ConsumableItemStrings);
            WireItemCatalog(personalItemInventoryRepository, TableAssetPaths.PersonalItemItemTable, TableAssetPaths.PersonalItemItemStrings);
            // 골드 상자는 기타 카테고리지만 교역품 그리드에 놓인다(Docs/설계/50번 §5.2).
            WireMiscItemCatalog(tradeGoodsInventoryRepository);
            // 골드 보유(설계 83번 §3.2) - 지갑(개인 골드)과 교역품 저장소(적재 골드)를 함께 읽는 유일한 곳. 둘 다 TryResolve로 찾는다.
            var goldHoldingsService = EditorUIBuilder.GetOrCreateManager<GoldHoldingsService>(uiManager.transform, nameof(GoldHoldingsService));

            // 마을 재고(설계 81번 §3.4)와 그 소비자 - 무역품 판매 목록·마구간 후보는 재고 저장소를 TryResolve로 찾는다.
            EditorUIBuilder.DestroyChildIfExists(uiManager.transform, RemovedPlaceholderTownShopStockProviderName);
            EditorUIBuilder.DestroyChildIfExists(uiManager.transform, RemovedPlaceholderCaravanAssetCandidateProviderName);
            var townStockRepository = EditorUIBuilder.GetOrCreateManager<InMemoryTownStockRepository>(uiManager.transform, nameof(InMemoryTownStockRepository));
            WireTownStockTable(townStockRepository);

            // 무역품 판매 목록(설계 81번 §3.5) - 마을 재고 저장소를 TryResolve로 찾아 아이템 테이블과 조인한다.
            var townShopStockProvider = EditorUIBuilder.GetOrCreateManager<TownShopStockProvider>(uiManager.transform, nameof(TownShopStockProvider));
            WireTownShopStockTables(townShopStockProvider);

            // 캐릭터 카탈로그와 고용 후보(설계 54번 §9). 카탈로그는 로스터·후보·고용 화면이 공유하고, 후보 제공자는 마을별 후보
            // 시스템이 생기면 함께 제거한다.
            var characterCatalogProvider = EditorUIBuilder.GetOrCreateManager<CharacterCatalogProvider>(uiManager.transform, nameof(CharacterCatalogProvider));
            WireCharacterCatalogTables(characterCatalogProvider);
            var mercenaryCandidateProvider = EditorUIBuilder.GetOrCreateManager<PlaceholderMercenaryCandidateProvider>(uiManager.transform, nameof(PlaceholderMercenaryCandidateProvider));
            // 사망 기록(설계 81번 §6.2) - 후보 제공자가 사망한 캐릭터를 월드에서 빼는 데 쓴다.
            var deceasedCharacterRepository = EditorUIBuilder.GetOrCreateManager<InMemoryDeceasedCharacterRepository>(uiManager.transform, nameof(InMemoryDeceasedCharacterRepository));

            // 마차·시설 카탈로그와 구매 후보(설계 56번 §8, 81번 §3.5). 후보는 마을 재고를 펼쳐 만든다.
            var caravanAssetCatalogProvider = EditorUIBuilder.GetOrCreateManager<CaravanAssetCatalogProvider>(uiManager.transform, nameof(CaravanAssetCatalogProvider));
            WireCaravanAssetCatalogTables(caravanAssetCatalogProvider);
            var caravanAssetCandidateProvider = EditorUIBuilder.GetOrCreateManager<CaravanAssetCandidateProvider>(uiManager.transform, nameof(CaravanAssetCandidateProvider));

            // 마차·시설 내구도(설계 91번 §3.2) - 보유 목록(IOwnedCaravanAssetReader)을 TryResolve로 찾는다. 전투 규칙·정산·마구간이 소비한다.
            var caravanAssetDurabilityManager = EditorUIBuilder.GetOrCreateManager<CaravanAssetDurabilityManager>(uiManager.transform, nameof(CaravanAssetDurabilityManager));

            // 전투 결과 반영(설계 79번 §5) - 반영 대상 저장소들(인벤토리·로스터·대열·활동·세션)을 TryResolve로만 찾는다. DependencyManager가
            // RegisterSelf를 전부 끝낸 뒤 ResolveDependencies를 돌리는 2단계 구조라 목록 순서와 무관하지만, 읽기 쉽게 소비자로서 맨 뒤에 둔다.
            var battleAftermathApplier = EditorUIBuilder.GetOrCreateManager<BattleAftermathApplier>(uiManager.transform, nameof(BattleAftermathApplier));

            // 이벤트·대화 이력과 발생 정보(Docs/설계/87번 §3·§4).
            var encounterHistoryStore = EditorUIBuilder.GetOrCreateManager<EncounterHistoryStore>(uiManager.transform, nameof(EncounterHistoryStore));
            var encounterContentProvider = EditorUIBuilder.GetOrCreateManager<EncounterContentProvider>(uiManager.transform, nameof(EncounterContentProvider));
            WireEncounterTable(encounterContentProvider);

            // 숙소 휴식(설계 105번)·마구간 매각(설계 104번).
            EditorUIBuilder.DestroyChildIfExists(uiManager.transform, RemovedPlaceholderInnRestServiceName);
            EditorUIBuilder.DestroyChildIfExists(uiManager.transform, RemovedPlaceholderCaravanAssetSaleServiceName);
            var innRestService = EditorUIBuilder.GetOrCreateManager<InnRestService>(uiManager.transform, nameof(InnRestService));
            var innRestEventCoordinator = EditorUIBuilder.GetOrCreateManager<InnRestEventCoordinator>(uiManager.transform, nameof(InnRestEventCoordinator)); // 휴식 중 이벤트(설계 109 §5.3)
            var caravanAssetSaleService = EditorUIBuilder.GetOrCreateManager<CaravanAssetSaleService>(uiManager.transform, nameof(CaravanAssetSaleService));

            // 퀘스트(설계 107번) - 상태 저장소·평판·최종 도착 신호·상인조합 게시판.
            EditorUIBuilder.DestroyChildIfExists(uiManager.transform, RemovedPlaceholderGuildQuestBoardName);
            var questManager = EditorUIBuilder.GetOrCreateManager<QuestManager>(uiManager.transform, nameof(QuestManager));
            WireQuestTable(questManager);
            var reputationManager = EditorUIBuilder.GetOrCreateManager<ReputationManager>(uiManager.transform, nameof(ReputationManager));
            var tripArrivalSignal = EditorUIBuilder.GetOrCreateManager<TripArrivalSignal>(uiManager.transform, nameof(TripArrivalSignal));
            var guildQuestBoard = EditorUIBuilder.GetOrCreateManager<GuildQuestBoard>(uiManager.transform, nameof(GuildQuestBoard));

            // 기능 해금(설계 137 §6.2) - 이력·날짜 알림으로 재판정한다.
            var unlockManager = EditorUIBuilder.GetOrCreateManager<UnlockManager>(uiManager.transform, nameof(UnlockManager));
            WireUnlockTable(unlockManager);
            // 시나리오 이동(설계 138 §4.1) - 테이블 조회·대기·대본 명령 `scenario_move`.
            var scenarioMoveManager = EditorUIBuilder.GetOrCreateManager<ScenarioMoveManager>(uiManager.transform, nameof(ScenarioMoveManager));
            WireScenarioMoveTable(scenarioMoveManager);
            // 플레이어 대화 상태(설계 145 §3) - 키워드·확정 대화·동행, 대본 명령 등록.
            var playerTalkManager = EditorUIBuilder.GetOrCreateManager<PlayerTalkManager>(uiManager.transform, nameof(PlayerTalkManager));
            // 메뉴 정보·지식 탭 내용(설계 159 §3).
            var journalProvider = EditorUIBuilder.GetOrCreateManager<JournalProvider>(uiManager.transform, nameof(JournalProvider));
            WireJournalTable(journalProvider);
            // 새 게임 시작·오프닝 대기(설계 141 §4.2).
            var newGameManager = EditorUIBuilder.GetOrCreateManager<NewGameManager>(uiManager.transform, nameof(NewGameManager));
            // Hub 오프닝 진행(설계 141 §5.2).
            var openingCoordinator = EditorUIBuilder.GetOrCreateManager<OpeningCoordinator>(uiManager.transform, nameof(OpeningCoordinator));
            // 마을 이벤트(설계 149 §3.2) - Hub 진입·시설 진입.
            var townEventCoordinator = EditorUIBuilder.GetOrCreateManager<TownEventCoordinator>(uiManager.transform, nameof(TownEventCoordinator));

            return new MonoBehaviour[]
            {
                placeholderRosterProvider,
                unitVisualCatalogProvider,
                formationRepository,
                unitConditionRepository,
                tacticsRepository,
                tripPlanSummaryProvider,
                tripCurrentLocationRepository,
                tripDestinationAssigner,
                worldMapProvider,
                roadDifficultyState,
                tripItineraryState,
                fieldFormationActivityRepository,
                playerCurrencyWallet,
                townFacilityAvailabilityProvider,
                tradeGoodsInventoryRepository,
                equipmentInventoryRepository,
                consumableInventoryRepository,
                personalItemInventoryRepository,
                goldHoldingsService,
                townStockRepository,
                townShopStockProvider,
                characterCatalogProvider,
                mercenaryCandidateProvider,
                deceasedCharacterRepository,
                caravanAssetCatalogProvider,
                caravanAssetCandidateProvider,
                caravanAssetDurabilityManager,
                battleAftermathApplier,
                encounterHistoryStore,
                encounterContentProvider,
                innRestService,
                innRestEventCoordinator,
                characterRecoveryManager,
                characterMortalityManager,
                caravanAssetSaleService,
                questManager,
                reputationManager,
                tripArrivalSignal,
                guildQuestBoard,
                unlockManager,
                scenarioMoveManager,
                playerTalkManager,
                journalProvider,
                newGameManager,
                openingCoordinator,
                townEventCoordinator,
            };
        }

        // 퀘스트 테이블(설계 107번 §4) - 워크북이 없어 자산이 없으면 null로 두고 QuestManager가 경고한다(퀘스트 없음).
        private static void WireQuestTable(QuestManager manager)
        {
            var so = new SerializedObject(manager);
            so.FindProperty("questTable").objectReferenceValue = AssetDatabase.LoadAssetAtPath<QuestTableAsset>(TableAssetPaths.QuestTable);
            so.ApplyModifiedProperties();
        }

        // 해금 테이블(설계 137 §5) - 워크북이 없어 자산이 없으면 null로 두고 UnlockManager가 경고한다(조건 모드에서 전부 잠김).
        private static void WireUnlockTable(UnlockManager manager)
        {
            var so = new SerializedObject(manager);
            so.FindProperty("table").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnlockTableAsset>(TableAssetPaths.UnlockTable);
            so.ApplyModifiedProperties();
        }

        // 표식·도로는 상행 준비 지도와 같은 프리팹. '현 위치'·'?' 아이콘은 이 창 전용(설계 138 §4.2).
        private static void WireScenarioMovePanel(ScenarioMovePanel panel)
        {
            var so = new SerializedObject(panel);
            so.FindProperty("cityMarkerPrefab").objectReferenceValue = TripMapPrefabs.GetOrCreateCityMarker();
            so.FindProperty("roadLinePrefab").objectReferenceValue = TripMapPrefabs.GetOrCreateRoadLine();
            so.FindProperty("currentLocationIcon").objectReferenceValue = UIArtAssets.LoadIcon(UIArtAssets.CurrentLocationIcon);
            so.FindProperty("unknownIcon").objectReferenceValue = UIArtAssets.LoadIcon(UIArtAssets.UnknownPlaceIcon);
            so.ApplyModifiedProperties();
        }

        private static void WireJournalTable(JournalProvider provider)
        {
            var so = new SerializedObject(provider);
            so.FindProperty("table").objectReferenceValue = AssetDatabase.LoadAssetAtPath<JournalTableAsset>(TableAssetPaths.JournalTable);
            so.ApplyModifiedProperties();
        }

        private static void WireScenarioMoveTable(ScenarioMoveManager manager)
        {
            var so = new SerializedObject(manager);
            so.FindProperty("table").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ScenarioMoveTableAsset>(TableAssetPaths.ScenarioMoveTable);
            so.ApplyModifiedProperties();
        }

        private static void WireWorldMapTables(WorldMapProvider provider)
        {
            var so = new SerializedObject(provider);
            so.FindProperty("cityMap").objectReferenceValue = LoadImportedTable<TripCityMapAsset>(TableAssetPaths.TripCityMap);
            so.FindProperty("cityStrings").objectReferenceValue = LoadImportedTable<TripCityStringsTableAsset>(TableAssetPaths.TripCityStringsTable);
            so.FindProperty("regionStrings").objectReferenceValue = LoadImportedTable<TripRegionStringsTableAsset>(TableAssetPaths.TripRegionStringsTable);
            so.ApplyModifiedProperties();
        }

        // 대본 실행(Docs/설계/87번 §7) - Yarn 구성 요소를 한 오브젝트에 모은다. 표시기는 Yarn 실행기의 표시 목록에 하나만 둔다(화면은 88·89가
        // IDialogueView로 연결). 자동 시작은 끈다 - 대본은 진행자가 고른 노드로만 시작한다. 공개 속성·메서드로 설정해 Yarn의 직렬화 필드 이름에 묶이지 않는다.
        private static YarnDialogueScriptRunner WireDialogueRunner(GameObject root)
        {
            var scriptRunner = EditorUIBuilder.GetOrCreateManager<YarnDialogueScriptRunner>(root.transform, "DialogueRunner");
            var go = scriptRunner.gameObject;
            var runner = EditorUIBuilder.GetOrAddComponent<Yarn.Unity.DialogueRunner>(go);
            var storage = EditorUIBuilder.GetOrAddComponent<YarnEncounterVariableStorage>(go);
            var bridge = EditorUIBuilder.GetOrAddComponent<YarnDialoguePresenterBridge>(go);

            var project = AssetDatabase.LoadAssetAtPath<Yarn.Unity.YarnProject>(EncounterTableImporter.YarnProjectPath);
            if (project != null) runner.SetProject(project);
            else Debug.LogWarning($"{EncounterTableImporter.YarnProjectPath}가 없어 DialogueRunner에 Yarn 프로젝트를 연결하지 못했다.");
            runner.VariableStorage = storage;
            runner.DialoguePresenters = new Yarn.Unity.DialoguePresenterBase[] { bridge };
            runner.autoStart = false;
            EditorUtility.SetDirty(runner);

            var so = new SerializedObject(scriptRunner);
            so.FindProperty("runner").objectReferenceValue = runner;
            so.FindProperty("storage").objectReferenceValue = storage;
            so.FindProperty("bridge").objectReferenceValue = bridge;
            so.ApplyModifiedPropertiesWithoutUndo();
            return scriptRunner;
        }

        // 자산이 아직 없으면(첫 실행 - Play로 임포트하기 전) 비워 둔다. 제공자는 경고만 내고 빈 목록으로 동작한다.
        private static void WireEncounterTable(EncounterContentProvider provider)
        {
            var so = new SerializedObject(provider);
            so.FindProperty("table").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EncounterTableAsset>(TableAssetPaths.EncounterTable);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 지도 마커·선 프리팹을 TripPanel에 연결한다(설계 69번 §7) - 예전엔 Hub 인스톨러 로그로 수동 연결을 안내했다.
        private static void WireTripMapPrefabs(TripPanel tripPanel)
        {
            var so = new SerializedObject(tripPanel);
            so.FindProperty("cityMarkerPrefab").objectReferenceValue = TripMapPrefabs.GetOrCreateCityMarker();
            so.FindProperty("gateMarkerPrefab").objectReferenceValue = TripMapPrefabs.GetOrCreateGateMarker();
            so.FindProperty("roadLinePrefab").objectReferenceValue = TripMapPrefabs.GetOrCreateRoadLine();
            so.ApplyModifiedProperties();
        }

        // 규모 목록·시설 최소 규모를 기본값(TownScaleDefaults)과 맞춘다(설계 58번 §5.2). 사용자가 인스펙터에서 바꾼 값은 유지한다(재실행
        // 안전성). 규모 목록은 비어 있을 때만 기본값으로 채운다 - 사용자가 추가·재정렬한 규모(순서 = 등급)를 덮어쓰지 않기 위해서다.
        // 시설 목록은 카탈로그 기준으로 새 시설만 기본 최소 규모로 추가하고, 카탈로그에서 사라진 시설은 걷어낸다.
        private static void SyncTownScaleSettings(TownScaleFacilityAvailabilityProvider provider)
        {
            var so = new SerializedObject(provider);

            var scales = so.FindProperty("scales");
            if (scales.arraySize == 0)
            {
                scales.arraySize = TownScaleDefaults.Scales.Length;
                for (var i = 0; i < TownScaleDefaults.Scales.Length; i++)
                {
                    var element = scales.GetArrayElementAtIndex(i);
                    element.FindPropertyRelative("id").stringValue = TownScaleDefaults.Scales[i].Id;
                    element.FindPropertyRelative("label").stringValue = TownScaleDefaults.Scales[i].Label;
                }
            }

            var minScales = so.FindProperty("facilityMinScales");
            var existing = new Dictionary<string, string>();
            for (var i = 0; i < minScales.arraySize; i++)
            {
                var element = minScales.GetArrayElementAtIndex(i);
                existing[element.FindPropertyRelative("facilityId").stringValue] = element.FindPropertyRelative("minScaleId").stringValue;
            }

            var facilityIds = TownFacilityCatalog.AllFacilityIds;
            minScales.arraySize = facilityIds.Count;
            for (var i = 0; i < facilityIds.Count; i++)
            {
                var facilityId = facilityIds[i];
                var element = minScales.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("facilityId").stringValue = facilityId;
                element.FindPropertyRelative("minScaleId").stringValue = existing.TryGetValue(facilityId, out var kept)
                    ? kept
                    : TownScaleDefaults.FacilityMinScale.TryGetValue(facilityId, out var fallback) ? fallback : TownScaleDefaults.Village;
            }

            so.FindProperty("cityMap").objectReferenceValue = LoadImportedTable<TripCityMapAsset>(TableAssetPaths.TripCityMap);
            so.ApplyModifiedProperties();
        }

        // Hub↔Field 씬 전환 연출용 커튼은 Bootstrap(영속) 스코프여야 한다 - 콘텐츠 씬 스코프 오브젝트는
        // 그 씬이 언로드되는 순간 함께 파괴되기 때문이다(Docs/설계/10-2026-08-26-씬전환_연출_아키텍처.md §5).
        // 스케일 모드는 Hub.unity/Field.unity 실측(uiScaleMode=0=ConstantPixelSize, scaleFactor=1)과
        // 반드시 일치해야 한다(2026-09-08 실전 확인 - Docs/Refactor/2026-09-08_Hub.md §2-3/§3 수정 K 정정).
        // ScaleWithScreenSize + referenceResolution 값을 콘텐츠 씬과 맞추는 걸로는 부족하다 -
        // SceneTransitionEffectController.PlayTransition이 contentRoot.rect.width(콘텐츠 캔버스의 1:1
        // 픽셀 단위 값)를 커튼의 anchoredPosition에 그대로 대입하는데, 커튼이 ScaleWithScreenSize라면
        // 그 값이 커튼 자신의 scaleFactor로 다시 배율되어(예: 1920x1080 화면에서 referenceResolution
        // 800x600이면 2.4배) 슬라이드 시작/도착 타이밍이 어긋나 커튼과 콘텐츠 사이에 빈 화면이 보이는
        // 회귀가 있었다(실전 확인). ConstantPixelSize로 맞추면 두 캔버스가 항상 "1 unit = 1 픽셀"로
        // 일치해 이 문제가 해상도와 무관하게 근본적으로 사라진다.
        private static void EnsureSceneTransitionCurtain(Transform managersRoot, SceneTransitionEffectController controller)
        {
            var canvas = EditorUIBuilder.GetOrCreateManager<Canvas>(managersRoot, "SceneTransitionCanvas");
            canvas.gameObject.layer = LayerMask.NameToLayer("UI");
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100; // Hub/Field 콘텐츠 씬 캔버스보다 항상 위에 그려지도록 충분히 높은 값

            var scaler = EditorUIBuilder.GetOrAddComponent<CanvasScaler>(canvas.gameObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            EditorUIBuilder.GetOrAddComponent<GraphicRaycaster>(canvas.gameObject);

            var curtainGo = EditorUIBuilder.GetOrCreateUIObject(canvas.transform, "Curtain");
            EditorUIBuilder.SetStretch(curtainGo.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureImage(curtainGo, Color.black);
            var canvasGroup = EditorUIBuilder.GetOrAddComponent<CanvasGroup>(curtainGo);
            var curtainView = EditorUIBuilder.GetOrAddComponent<SceneTransitionCurtainView>(curtainGo);
            curtainGo.SetActive(false); // 평상시엔 숨김 - SceneTransitionEffectController.PlayTransition이 Show()로 켠다

            var curtainSerialized = new SerializedObject(curtainView);
            curtainSerialized.FindProperty("canvasGroup").objectReferenceValue = canvasGroup;
            curtainSerialized.ApplyModifiedProperties();

            var loadingBar = EnsureSceneLoadingBar(curtainGo.transform);

            var controllerSerialized = new SerializedObject(controller);
            controllerSerialized.FindProperty("curtain").objectReferenceValue = curtainView;
            controllerSerialized.FindProperty("loadingBar").objectReferenceValue = loadingBar;
            controllerSerialized.ApplyModifiedProperties();
        }

        // 커튼 위 로딩바(Docs/설계/67번 §4.7): "로딩 중" 문구 + 게이지 + 현재 작업 이름 + 백분율. 커튼의 자식이라 커튼과 함께 켜지고,
        // 평상시엔 숨김 - 연출 컨트롤러가 로딩 중에만 보인다.
        private static SceneLoadingBarView EnsureSceneLoadingBar(Transform curtain)
        {
            var bar = EditorUIBuilder.GetOrCreateUIObject(curtain, "LoadingBar");
            EditorUIBuilder.SetAnchors(bar.GetComponent<RectTransform>(), new Vector2(0.3f, 0.1f), new Vector2(0.7f, 0.24f));

            var title = EditorUIBuilder.GetOrCreateUIObject(bar.transform, "Title");
            EditorUIBuilder.SetAnchors(title.GetComponent<RectTransform>(), new Vector2(0f, 0.66f), Vector2.one);
            EditorUIBuilder.EnsureLabel(title.transform, "로딩 중", autoSize: true, minFontSize: 14f, maxFontSize: 28f).color = Color.white;

            var gauge = EditorUIBuilder.GetOrCreateUIObject(bar.transform, "Gauge");
            EditorUIBuilder.SetAnchors(gauge.GetComponent<RectTransform>(), new Vector2(0f, 0.4f), new Vector2(1f, 0.58f));
            var gaugeImage = EditorUIBuilder.EnsureImage(gauge, new Color(0.25f, 0.25f, 0.25f, 1f));
            gaugeImage.raycastTarget = false;
            // 채움은 채움 영역 안에 둔다 - 게이지 아트의 안쪽 여백(설계 132 §2).
            var fillArea = EditorUIBuilder.EnsureGaugeFillArea(gauge.transform);
            var fill = EditorUIBuilder.GetOrCreateUIObject(fillArea, "Fill");
            var fillRect = fill.GetComponent<RectTransform>();
            EditorUIBuilder.SetAnchors(fillRect, Vector2.zero, new Vector2(0f, 1f));
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            var fillImage = EditorUIBuilder.EnsureImage(fill, new Color(0.9f, 0.8f, 0.45f, 1f));
            fillImage.raycastTarget = false;
            // 게이지 아트(기획 131) - 단색을 덮어쓴다.
            UIArtSkin.ApplyAnchoredGauge(gaugeImage, fillArea, fillImage);

            var step = EditorUIBuilder.GetOrCreateUIObject(bar.transform, "Step");
            EditorUIBuilder.SetAnchors(step.GetComponent<RectTransform>(), Vector2.zero, new Vector2(0.8f, 0.34f));
            var stepLabel = EditorUIBuilder.EnsureLabel(step.transform, string.Empty, autoSize: true, minFontSize: 12f, maxFontSize: 20f);
            stepLabel.alignment = TextAlignmentOptions.MidlineLeft;
            stepLabel.color = Color.white;

            var percent = EditorUIBuilder.GetOrCreateUIObject(bar.transform, "Percent");
            EditorUIBuilder.SetAnchors(percent.GetComponent<RectTransform>(), new Vector2(0.8f, 0f), new Vector2(1f, 0.34f));
            var percentLabel = EditorUIBuilder.EnsureLabel(percent.transform, string.Empty, autoSize: true, minFontSize: 12f, maxFontSize: 20f);
            percentLabel.alignment = TextAlignmentOptions.MidlineRight;
            percentLabel.color = Color.white;

            var view = EditorUIBuilder.GetOrAddComponent<SceneLoadingBarView>(bar);
            var so = new SerializedObject(view);
            so.FindProperty("fill").objectReferenceValue = fillRect;
            so.FindProperty("stepLabel").objectReferenceValue = stepLabel;
            so.FindProperty("percentLabel").objectReferenceValue = percentLabel;
            so.ApplyModifiedProperties();

            bar.SetActive(false);
            return view;
        }

        private static void WireFieldBattleViewPrefabs(FieldUIController fieldUIController)
        {
            var so = new SerializedObject(fieldUIController);
            so.FindProperty("battleCharacterViewPrefab").objectReferenceValue = EditorBattleWorldBuilder.GetOrCreateBattleCharacterViewPrefab();
            so.FindProperty("battleProtectedViewPrefab").objectReferenceValue = EditorBattleWorldBuilder.GetOrCreateBattleProtectedViewPrefab();
            so.FindProperty("battlePendingReinforcementViewPrefab").objectReferenceValue = EditorBattleWorldBuilder.GetOrCreateBattlePendingReinforcementViewPrefab();
            so.ApplyModifiedProperties();
        }

        // 기본값 채우기 메뉴로 항목을 보장한 뒤 라이브러리를 연결한다(설계 130 §6.6).
        private static void WireUnitVisualCatalog(UnitVisualCatalogProvider provider)
        {
            var so = new SerializedObject(provider);
            so.FindProperty("library").objectReferenceValue = Art.UnitVisualDefaultsFiller.Fill();
            so.ApplyModifiedProperties();
        }

        // 아이템 카테고리 4종이 전부 같은 필드 이름(itemTable/itemStrings)을 쓰므로 경로만 받는 공용
        // 배선 헬퍼 하나로 처리한다(Docs/설계/35번 §8 - 클래스 공유 결정과 같은 DRY 이유).
        private static void WireItemCatalog(Component repository, string dataAssetPath, string stringAssetPath)
        {
            var so = new SerializedObject(repository);
            so.FindProperty("itemTable").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemDefinitionTableAsset>(dataAssetPath);
            so.FindProperty("itemStrings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemStringTableAsset>(stringAssetPath);
            so.ApplyModifiedProperties();
        }

        private static void WireMiscItemCatalog(PlaceholderTradeGoodsInventoryRepository repository)
        {
            var so = new SerializedObject(repository);
            so.FindProperty("miscItemTable").objectReferenceValue = LoadImportedTable<ItemDefinitionTableAsset>(TableAssetPaths.MiscItemTable);
            so.FindProperty("miscItemStrings").objectReferenceValue = LoadImportedTable<ItemStringTableAsset>(TableAssetPaths.MiscItemStrings);
            so.ApplyModifiedProperties();
        }

        // 재고 테이블은 설계 81번에서 처음 생기는 자산이라 LoadImportedTable로 누락을 경고한다(Play로 먼저 임포트).
        private static void WireTownStockTable(InMemoryTownStockRepository repository)
        {
            var so = new SerializedObject(repository);
            so.FindProperty("stockTable").objectReferenceValue = LoadImportedTable<TownStockTableAsset>(TableAssetPaths.TownStockTable);
            so.ApplyModifiedProperties();
        }

        private static void WireTownShopStockTables(TownShopStockProvider provider)
        {
            var so = new SerializedObject(provider);
            so.FindProperty("tradeGoodsItemTable").objectReferenceValue = LoadImportedTable<ItemDefinitionTableAsset>(TableAssetPaths.TradeGoodsItemTable);
            so.FindProperty("tradeGoodsItemStrings").objectReferenceValue = LoadImportedTable<ItemStringTableAsset>(TableAssetPaths.TradeGoodsItemStrings);
            so.ApplyModifiedProperties();
        }

        // 직업명 테이블은 설계 54번에서 처음 생기는 자산이라 LoadImportedTable로 누락을 경고한다.
        private static void WireCharacterCatalogTables(CharacterCatalogProvider provider)
        {
            var so = new SerializedObject(provider);
            so.FindProperty("characterStatsTable").objectReferenceValue = LoadImportedTable<CharacterStatsTableAsset>(TableAssetPaths.CharacterStatsTable);
            so.FindProperty("characterStringsTable").objectReferenceValue = LoadImportedTable<CharacterStringsTableAsset>(TableAssetPaths.CharacterStringsTable);
            so.FindProperty("mercenaryClassStringsTable").objectReferenceValue = LoadImportedTable<MercenaryClassStringsTableAsset>(TableAssetPaths.MercenaryClassStringsTable);
            so.ApplyModifiedProperties();
        }

        private static void WireCaravanAssetCatalogTables(CaravanAssetCatalogProvider provider)
        {
            var so = new SerializedObject(provider);
            so.FindProperty("wagonTable").objectReferenceValue = LoadImportedTable<CaravanAssetTableAsset>(TableAssetPaths.WagonTable);
            so.FindProperty("wagonStrings").objectReferenceValue = LoadImportedTable<CaravanAssetStringsTableAsset>(TableAssetPaths.WagonStrings);
            so.FindProperty("facilityTable").objectReferenceValue = LoadImportedTable<CaravanAssetTableAsset>(TableAssetPaths.FacilityTable);
            so.FindProperty("facilityStrings").objectReferenceValue = LoadImportedTable<CaravanAssetStringsTableAsset>(TableAssetPaths.FacilityStrings);
            so.ApplyModifiedProperties();
        }

        // 테이블 자산은 임포트(Play 진입 시 자동, 또는 Tools/Game/Table 메뉴)가 처음 만든다. 자산이 생기기 전에 이 인스톨러를 돌리면
        // 참조가 빈 채로 저장돼 판매 목록이 조용히 비는 문제가 있었다(설계 50번 제작 검증) - 빠진 자산을 경고로 드러낸다.
        private static T LoadImportedTable<T>(string assetPath) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                Debug.LogWarning($"'{assetPath}' 테이블 자산이 아직 없다 - Play 1회(자동 임포트) 후 Build Bootstrap Scene을 다시 실행하라.");
            }
            return asset;
        }

        private static void SyncManagedComponents(DependencyManager dependencyManager, MonoBehaviour[] managedComponents)
        {
            var serializedDependencyManager = new SerializedObject(dependencyManager);
            var managedComponentsProperty = serializedDependencyManager.FindProperty("managedComponents");

            managedComponentsProperty.arraySize = managedComponents.Length;
            for (var i = 0; i < managedComponents.Length; i++)
            {
                managedComponentsProperty.GetArrayElementAtIndex(i).objectReferenceValue = managedComponents[i];
            }

            serializedDependencyManager.ApplyModifiedProperties();
        }
    }
}
