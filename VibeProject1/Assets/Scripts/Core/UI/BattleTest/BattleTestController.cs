using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 배틀 테스트 씬(독립 단일 씬) 전체를 조율한다. Field 씬의 FieldUIController/
    /// FieldEncounterFlowCoordinator에 해당하지만, 이동 뷰·씬 전환 연출·인카운터 판정이 전혀 없는
    /// 단순한 상황이라 하나의 클래스로 충분하다. 배치(정비창)는 이 씬에서 쓰지 않는다 - 아군도 적과
    /// 같은 자유 드래그 팔레트(BattleTestUnitPaletteView)로 배치하므로 등록할 IFormationPanel이
    /// 없다. 방향성 지시(전술)만은 실제 TacticsPanel을 그대로 재사용한다.
    /// 방향성 지시 패널 등록(RegisterTacticsUI)은 SceneUIRoot.Awake()가 채우는 elementsById에
    /// 의존하는데, DependencyManager.Awake()가 다른 GameObject의 Awake보다 먼저 실행될 수도 있어
    /// (Unity는 서로 다른 루트 오브젝트 간 Awake 순서를 보장하지 않는다) 그 시점(ResolveDependencies)에는
    /// 아직 비어있을 위험이 있다 - 실제 등록/버튼 배선은 모든 Awake가 끝난 뒤 보장되는 Start()로 미룬다.
    /// </summary>
    public class BattleTestController : MonoBehaviour, IManagedComponent
    {
        [SerializeField] private Button startBattleButton;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button tacticsButton;
        [SerializeField] private Transform allyContainer;
        [SerializeField] private Transform enemyContainer;
        [SerializeField] private BattleCharacterUnitView characterViewPrefab;
        [SerializeField] private BattleProtectedUnitView protectedViewPrefab;
        [SerializeField] private BattleFieldWorldCameraView cameraView;
        [SerializeField] private BattleBackgroundGridView backgroundView;
        [SerializeField] private BattleTestUnitPaletteView paletteView;
        [SerializeField] private BattleTestResultPopupView resultPopupView;
        [SerializeField] private BattleTestUnitInfoPanelView unitInfoPanelView;
        [SerializeField] private BattleTestUnitPickerView unitPickerView;
        [SerializeField] private BattleTestSpawnPointPanelView spawnPointPanelView;
        // 다른 GameObject(BattleManager)에 있는 컴포넌트라 GetComponent로 못 찾는다 - 인스톨러가
        // 직접 연결한다(ManagerHierarchyInstaller의 WireFieldBattleViewPrefabs와 같은 패턴).
        [SerializeField] private BattleTestSimulationRule battleTestSimulation;

        // Field 진입과 같은 로딩 화면(Docs/설계/170번 §11).
        [SerializeField] private SceneTransitionCurtainView curtain;
        [SerializeField] private SceneLoadingBarView loadingBar;

        private readonly BattleViewPresenter viewPresenter = new();

        private IDependencyResolver registrar;
        private IBattleController battleController;
        private BattleTestFloorLayoutSource floorSource;
        private IPanelNavigator uiManager;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            // 이 씬 안에서만 쓰이는 조율자라 등록할 인터페이스가 없다.
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            this.registrar = registrar;

            battleController = registrar.Resolve<IBattleController>();
            var simulationEvents = registrar.Resolve<IBattleSimulationEvents>();
            viewPresenter.Bind(simulationEvents);
            // 전투 중 신규 소환 유령(설계 25번 §6.3)은 이 씬 전용 Spawn/OnUnitAdded 경로가
            // 대신하므로(§1 클래스 요약 주석) null로 배선한다 - BattleViewPresenter가 null이면
            // 그 기능만 자연히 비활성화된다.
            viewPresenter.RebindViews(allyContainer, enemyContainer, characterViewPrefab, protectedViewPrefab, null, cameraView, backgroundView);

            registrar.Resolve<IBattleResultSource>().OnBattleEnded += HandleBattleEnded;

            // 실제 전투와 같은 배치 맵(기획 164 §4-6). 없으면 바닥 뷰가 단일 그림으로 물러난다.
            if (registrar.TryResolve<IBattleFloorLayoutSource>(out var layoutSource))
            {
                floorSource = new BattleTestFloorLayoutSource(layoutSource);
                backgroundView.SetLayoutSource(floorSource);
            }

            // Field와 같은 준비 작업을 Field 이름으로 등록한다 - 바닥 맵 매니저도 Field 작업으로 등록하므로 한 목록으로 실행된다.
            if (registrar.TryResolve<ISceneLoadingTaskRegistry>(out var loadingTasks))
            {
                loadingTasks.Register(ContentSceneId.Field, BattleViewLoadingTask.Create(() => backgroundView));
            }
        }

        private void Start()
        {
            uiManager = registrar.Resolve<IPanelNavigator>();
            var tacticsRepository = registrar.Resolve<ITacticsRepository>();

            var tacticsPanel = GetComponent<ITacticsPanel>();
            var panelRegistrar = GetComponent<IPanelRegistrar>();
            // TacticsPanel.RegisterTacticsUI가 SceneUIRoot를 매개변수로 받도록 바뀌어(Docs/Refactor/
            // 2026-09-08_Hub.md §3 수정 J) 이 씬도 직접 조회해 넘긴다 - Hub/Field처럼 전용 XxxUIWiring이
            // 없는 독립 씬이라 여기서 1회만 조회한다.
            if (SceneUIRootLocator.TryFind(gameObject.scene.name, out var sceneUIRoot))
            {
                tacticsPanel.RegisterTacticsUI(sceneUIRoot, tacticsRepository, uiManager);
                panelRegistrar.RegisterPopupPanel(tacticsPanel);
            }

            tacticsButton.onClick.AddListener(() => uiManager.Open(UIPanelIds.Tactics));
            startBattleButton.onClick.AddListener(HandleStartClicked);
            pauseButton.onClick.AddListener(() => battleTestSimulation.Pause());
            resetButton.onClick.AddListener(() => battleTestSimulation.ResetToSetup());

            paletteView.Bind(battleTestSimulation, registrar.TryResolve<IUnitVisualReader>(out var visualReader) ? visualReader : null);
            unitPickerView.Bind(HandleUnitClicked);
            unitPickerView.BindSpawnPointHandler(spawnPointPanelView.Show);
            battleTestSimulation.OnReset += HandleSimulationReset;
            battleTestSimulation.OnUnitAdded += HandleUnitAdded;
            battleTestSimulation.OnEnemyRosterCleared += HandleEnemyRosterCleared;
            unitInfoPanelView.PlacementCancelled += HandlePlacementCancelled;

            // 세팅 단계(전투 시작 전)에도 카메라 팬/줌이 동작해야 하므로, 첫 전투가 시작되기 전에
            // 미리 한 번 경계를 잡아둔다(안 하면 RecomputeBounds가 한 번도 안 불려 팬/줌이 원점에
            // 고정된다) - 실제 전투가 시작되면 BattleViewPresenter.Present()가 그 시점의 fieldRadius로
            // 다시 정확하게 잡아준다. BattleTest 프리셋 - 요구사항: 이 씬은 전장 정사각형 밖으로도
            // 자유롭게 드래그팬할 수 있어야 한다(Field 씬은 프리셋을 안 바꿔 기존 제약 그대로).
            cameraView.ApplyPreset(CameraPreset.BattleTest);
            cameraView.ConfigureFieldBounds(battleTestSimulation.FieldLayout.ComputeFieldRadius(battleTestSimulation.FieldLayout.Extent));

            // 요구사항: 바닥 배경 타일이 전투 시작 전(세팅 단계)부터 보여야 한다 - 원래
            // BattleBackgroundGridView.ConfigureField는 BattleViewPresenter.Present()(전투 시작 시)에만
            // 호출돼, 그전까지는 타일 풀 자체가 비어 있었다(비활성화가 아니라 아예 생성 전).
            // 준비 작업보다 먼저 깔면 바닥 맵·구름·풀이 로딩 밖에서 만들어져 Field와 조건이 달라진다.
            PlayFieldLoading(ConfigureFloor);
        }

        // Field 진입의 로딩 절차를 이 씬 안에서 되풀이한다 - 씬 전환이 없어 불러오기는 이미 끝난 것으로 친다. 커튼이 입력도 막아
        // 준비가 끝나기 전에는 배치나 전투 시작을 할 수 없다.
        private void PlayFieldLoading(Action onReady)
        {
            if (curtain == null || loadingBar == null || !registrar.TryResolve<ISceneLoadingSequence>(out var loading)
                || !registrar.TryResolve<ISceneLoadingProgressReader>(out var progress))
            {
                Debug.LogWarning($"{nameof(BattleTestController)}: 로딩 화면이 연결되지 않아 준비 없이 시작한다(Build Battle Test Scene 재실행 확인).", this);
                onReady();
                return;
            }

            loading.Begin(ContentSceneId.Field.ToString(), hasPreviousScene: false);
            loadingBar.Bind(progress);
            curtain.Show();
            loadingBar.Show();
            loading.CompleteCurrent();
            loading.RunRemaining(() =>
            {
                onReady();
                loadingBar.Hide();
                curtain.FadeOut(this, SceneTransitionEffectController.FadeOutDurationSeconds, onComplete: null);
            });
        }

        private void ConfigureFloor()
            => backgroundView.ConfigureField(battleTestSimulation.FieldLayout.ComputeSpawnRadius(battleTestSimulation.FieldLayout.Extent));

        // BattleViewPresenter는 OnSimulationBuilt(Evaluate() 1회)에만 반응해 유닛 뷰를 스폰하므로,
        // 팔레트로 추가된 유닛(세팅 단계 미리보기 포함)은 이 컨트롤러가 직접 뷰를 만들어줘야 눈에
        // 보인다 - BattleViewPresenter의 같은 풀에서 꺼낸다(Docs/Refactor/2026-10-26_씬전용.md A-3, 생성 경로 하나).
        // 세팅 단계(!IsRunning)인 유닛에만 클릭 대상(BattleTestUnitClickTarget)을 켠다 - 전투 중
        // 실시간 추가 유닛은 이미 싸우고 있어 "배치 취소"/수치 조절 대상이 아니다. 풀 재사용 뷰라 이미 붙어 있으면 다시 쓴다
        // (반환되며 꺼진다 - BattleTestUnitClickTarget.OnDisable).
        private void HandleUnitAdded(IBattleCombatant unit, bool isAlly, int entryId)
        {
            var view = viewPresenter.SpawnCharacter(unit, isAlly);
            if (view == null)
            {
                Debug.LogWarning($"{nameof(BattleTestController)}: allyContainer/enemyContainer 또는 characterViewPrefab이 비어 있어 유닛 뷰를 만들지 못했다(인스톨러 배선 확인).");
                return;
            }

            if (!battleTestSimulation.IsRunning)
            {
                if (!view.TryGetComponent<BattleTestUnitClickTarget>(out var clickTarget)) clickTarget = view.gameObject.AddComponent<BattleTestUnitClickTarget>();
                clickTarget.Initialize(isAlly, entryId);
            }
        }

        // 배치 취소(정보 패널) - 시뮬레이션 로스터 제거는 패널이 했고, 뷰는 풀로 돌려보낸다.
        private void HandlePlacementCancelled(BattleTestUnitClickTarget target)
        {
            if (target != null) viewPresenter.Release(target.GetComponent<BattleCharacterUnitView>());
        }

        private void HandleUnitClicked(BattleTestUnitClickTarget target) => unitInfoPanelView.Show(target);

        // 이미 진행 중(일시정지 포함)이면 재개만 하고 다시 짓지 않는다 - 그렇지 않으면 "중지" 뒤
        // "시작"을 누를 때마다 매번 새 전투로 재시작돼 버린다. 요구사항은 시작/중지/리셋 3버튼만
        // 요구하므로 "재개"는 시작 버튼이 겸한다. 다만 승패가 이미 갈린 뒤(IsFinished)라면 재개할
        // 대상이 없으므로 리셋 없이도 새로 시작한다.
        // 새 전투를 짓기 직전에 세팅 단계 미리보기 뷰를 모두 풀로 돌려보낸다 - 미리보기와 실제 전투 뷰가
        // 같은 풀을 쓰므로, Present()가 곧바로 그 뷰를 다시 꺼내 시뮬레이션 유닛에 묶는다.
        private void HandleStartClicked()
        {
            resultPopupView.Hide();
            unitInfoPanelView.Hide();
            spawnPointPanelView.Hide();
            uiManager.Close(UIPanelIds.Tactics);

            if (!battleTestSimulation.IsRunning || battleTestSimulation.IsFinished)
            {
                ClearSpawnedViews();
                battleController.StartBattle();
            }
            battleController.ResumeSimulation();
        }

        private void HandleBattleEnded(BattleResult result) => resultPopupView.Show(result);

        private void HandleSimulationReset()
        {
            resultPopupView.Hide();
            unitInfoPanelView.Hide();
            spawnPointPanelView.Hide();
            ClearSpawnedViews();
            // 리셋마다 다른 바닥으로 - 전투 시작 때가 아니라 지금 바꿔야 배치 중 보던 바닥에서 그대로 싸운다.
            floorSource?.Release();
            ConfigureFloor();
        }

        // 적 구성 편집 패널의 "적용"이 로스터를 통째로 다시 채우기 직전에 발행된다 - 아군 미리보기는
        // 그대로 두고 적 쪽만 비운다(OnReset과 달리 전체를 지우면 안 된다).
        private void HandleEnemyRosterCleared()
        {
            unitInfoPanelView.Hide(); // 지워질 적 유닛을 패널이 참조 중이었을 수 있다.
            viewPresenter.ClearSide(isAlly: false);
        }

        // 리셋은 다음 전투 시작을 기다리지 않고 즉시 지워야 한다 - 미리보기·전투 뷰 모두 같은 풀이라 한 번에 반환된다.
        private void ClearSpawnedViews() => viewPresenter.ClearAll();
    }
}
