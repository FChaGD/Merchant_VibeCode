using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// PlaceholderBattleResultRule을 대체하는 실제 전투 시뮬레이션. BattleManager가
    /// GetComponent&lt;IBattleResultRule&gt;()로 조회하므로 이 컴포넌트를 붙이는 것만으로 교체된다
    /// (BattleManager 무변경). 승패 조건: 적 전멸(사망+도주)=Victory, 모든 마차 파괴 또는 전투 가능 아군
    /// (캐릭터+시설) 없음=Defeat(Docs/기획/시스템/73번).
    /// </summary>
    public class LiveBattleSimulationRule : MonoBehaviour, IBattleResultRule, IRequiresFormationReader, IRequiresCaravanRoster, IRequiresTacticsReader, IRequiresUnitConditionRepository, IRequiresFieldFormationActivityRepository, IRequiresTradeGoodsReader, IRequiresCaravanAssetDurability, IRequiresUnitVisualReader, IRequiresCharacterMortality, IBattleSimulationEvents, IPausableBattleSimulation, IObstacleFieldDebugSource, IExpectedBattleUnitReader
    {
        // 직업→역할군 매핑 - 실제 데이터(직업별 항목)는 에디터에서 에셋을 만들어 채운다
        // (Docs/설계/12번 §2.1). 비어있으면 UnitTacticsProfileResolver가 경고 후 기본값으로 대체한다.
        [SerializeField] private MercenaryRoleGroupMapAsset roleGroupMap;

        // 엑셀 임포트 결과 테이블(Docs/설계/17번 §6) - roleGroupMap과 같은 배선 전례(소비자별
        // SerializeField + 인스톨러가 채움). statProvider/enemyProvider는 이 값들을 참조해야 해서
        // 더 이상 인라인 필드 초기화(readonly)로 만들 수 없어 Awake()에서 대입한다.
        [SerializeField] private CharacterStatsTableAsset characterStatsTable;
        [SerializeField] private EnemyStatsTableAsset enemyStatsTable;
        [SerializeField] private EnemyEncounterCompositionTableAsset enemyEncounterCompositionTable;
        // 유닛 시각 정의(설계 129 §5.2·130 검진 8번) - 배틀 테스트와 같은 그림·타격 값·대체 도형을 실제 전투 유닛에 넘긴다. BattleManager가 주입하고,
        // 없으면(옛 씬·테스트 직접 생성) 전부 기존 도형·즉시 피해.
        private IUnitVisualReader visualReader;
        private IUnitVisualReader ArtSource => visualReader ?? UnitArtSource.None;

        public void SetUnitVisualReader(IUnitVisualReader reader) => visualReader = reader;

        private IBattleUnitStatProvider statProvider;
        private readonly IEncounterSpawnPointSelector spawnSelector = new UniformRandomSpawnPointSelector();
        private IEnemyCompositionProvider enemyProvider;
        // 아군 좌표 변환과 스폰/반지름 계산은 서로 다른 인터페이스지만 구현은 하나 - 내부 헬퍼
        // 공유 때문에 클래스까지 나누지 않았다(BattleFieldLayout, Docs/설계/12번 §5.2).
        private readonly BattleFieldLayout sharedFieldLayout = new();
        private IAllyPositionLayout FieldPositionLayout => sharedFieldLayout;
        private IBattleFieldGeometry FieldGeometry => sharedFieldLayout;
        private readonly IDamageFormula damageFormula = new PlaceholderDamageFormula();
        private readonly IUnitSpatialQuery spatialQuery = new LinearScanUnitSpatialQuery();

        private IFormationReader formationReader;
        private ICaravanRosterProvider rosterProvider;
        private ITacticsReader tacticsReader;
        private IUnitConditionRepository unitConditionRepository;
        private IFieldFormationActivityRepository fieldActivityRepository;
        // 상단 물류품 조회(설계 79번 §3.2) - 없으면(인스톨러 미실행 등) 원장이 비어 화물 손실 없이 전투만 진행된다.
        private IInventoryReader tradeGoodsReader;
        // 마차·시설 내구도(설계 91번 §4.1) - 없으면(Bootstrap 미재빌드) ProtectedUnitTuning.MaxHp로 꽉 찬 채 시작한다.
        private ICaravanAssetDurabilityReader durabilityReader;
        // 사망 가능 여부(기획 156 §3.4) - 없으면(Bootstrap 미재빌드) 전원 사망 가능.
        private ICharacterMortalityReader mortalityReader;
        // 이번 전투의 마차·시설 - 종료 시 결과 기록(ProtectedUnitRecord)을 만든다. BuildSimulation()마다 새로 채운다.
        private readonly List<BattleProtectedUnit> battleProtectedUnits = new();
        private BattleSimulationLoop simulation;
        // 이번 전투의 화물 기록(설계 79번 §3.2) - BuildSimulation()마다 새로 만들고 Report()에서 보고서로 넘긴다.
        private BattleCargoLedger cargoLedger;
        // 이번 전투의 적 종류 - BuildEnemies()가 채우고 Report()에서 결과로 넘긴다.
        private string currentEnemyType;
        private Action<BattleResult> onResult;
        private bool resultReported;
        // 이번 전투에 참여한 아군의 unitId - 전투 종료 시 각자 최종 HP를 unitConditionRepository에
        // 되돌려 쓰기 위해 BuildAllies()가 채워둔다(설계 15번 §3). BuildSimulation()마다 새로 채운다.
        private readonly List<(string unitId, IBattleCombatant unit)> allyUnitIds = new();

        // BuildSimulation()이 만든 진영 공용 협력 객체들 - 원래는 지역 변수였지만, 전투 중 Field 배치
        // 타이머가 완료돼 새 아군을 늦게 합류시킬 때(설계 25번 §6) BuildSimulation() 스코프 밖에서도
        // 같은 인스턴스를 재사용해야 해서 필드로 승격했다(BattleTestSimulationRule이 같은 이유로
        // 이미 필드 캐싱을 쓰고 있는 것과 동일한 패턴). Evaluate()마다(=전투 시작마다) 새로 채워진다.
        private PartyMorale midBattleAllyMorale;
        private MoraleWaveCoordinator midBattleAllyWaveCoordinator;
        private IUnitTacticsProfileResolver midBattleTacticsProfileResolver;
        private float midBattleStandardActivityRadius;
        private float midBattleFieldRadius;
        private float midBattleFleeTravelDistance;
        private FrontlineFormationCoordinator midBattleFrontlineCoordinator;
        private RangedSurroundCoordinator midBattleRangedSurroundCoordinator;
        // 마차·시설 장애물(Docs/설계/72번 §5) - 증원 캐릭터도 이번 전투와 같은 장애물 정보를 받아야 해서 필드로 둔다.
        private IObstacleNavigator midBattleObstacleNavigator = NullObstacleNavigator.Instance;
        // 이번 전투 투사체(설계 128 §5.4) - 장애물과 같은 이유로 필드에 둔다(전투 중 증원 유닛이 같은 인스턴스를 받아야 함).
        private BattleProjectileSystem midBattleProjectiles;
        // 이번 전투의 유닛끼리 밀어내기·옆 돌기(설계 161) - 같은 이유로 필드.
        private UnitCrowd midBattleCrowd;

        // 디버깅 전용(BattleObstacleGizmoView) - 장애물이 없는 전투면 null.
        public BattleObstacleField DebugObstacleField => midBattleObstacleNavigator as BattleObstacleField;

        // 화면(커튼)이 완전히 드러나기 전까지는 유닛 위치만 잡아두고 틱은 멈춰둔다(사용자 확정) -
        // 안 그러면 페이드 아웃 도중 반투명해진 커튼 너머로 이미 움직이는 전투가 비쳐 보인다.
        // Evaluate()가 매 전투 시작 시 다시 true로 세팅하고, ResumeSimulation()이 걷힘 완료 시
        // false로 풀어준다(FieldEncounterFlowCoordinator 참고).
        private bool paused;
        // 매 프레임 대리자를 새로 만들지 않게 보관한다.
        private Func<bool> runTick;

        public event Action<BattleSimulationLoop> OnSimulationBuilt;
        public event Action<IBattleCombatant> OnAllySpawnedMidBattle;
        public event Action<IReadOnlyList<PendingReinforcementInfo>> OnPendingReinforcementsChanged;

        private void Awake()
        {
            statProvider = new TableBattleUnitStatProvider(characterStatsTable);
            enemyProvider = new TableEnemyTypeCompositionProvider(enemyStatsTable, enemyEncounterCompositionTable);
        }

        // BattleManager.ResolveDependencies가 IRequiresFormationReader/IRequiresCaravanRoster/
        // IRequiresTacticsReader로 캐스팅해 호출한다.
        public void SetFormationReader(IFormationReader reader) => formationReader = reader;
        public void SetCaravanRoster(ICaravanRosterProvider provider) => rosterProvider = provider;
        public void SetTacticsReader(ITacticsReader reader) => tacticsReader = reader;
        public void SetUnitConditionRepository(IUnitConditionRepository repository) => unitConditionRepository = repository;
        public void SetTradeGoodsReader(IInventoryReader reader) => tradeGoodsReader = reader;
        public void SetCharacterMortalityReader(ICharacterMortalityReader reader) => mortalityReader = reader;
        public void SetCaravanAssetDurabilityReader(ICaravanAssetDurabilityReader reader) => durabilityReader = reader;

        // BattleManager.ResolveDependencies가 IRequiresFieldFormationActivityRepository로 캐스팅해
        // 호출한다(설계 25번 §6.1). 구독은 여기서 한 번만 건다 - 이 세터 자체가 게임 세션당 1회만
        // 호출되는 배선 시점이라(다른 SetXxx들과 동일 자리) 중복 구독 걱정이 없다.
        public void SetFieldFormationActivityRepository(IFieldFormationActivityRepository repository)
        {
            fieldActivityRepository = repository;
            fieldActivityRepository.OnActivityCompleted += HandleFieldActivityCompleted;
        }

        public void Evaluate(Action<BattleResult> onResult)
        {
            this.onResult = onResult;
            resultReported = false;
            paused = true;
            simulation = BuildSimulation();
            OnSimulationBuilt?.Invoke(simulation);
            // 실제 캐릭터(OnSimulationBuilt)와 같은 시점에 유령도 배치한다(사용자 확정, 2026-09-05) -
            // Update()는 paused 동안 호출되지 않아(§ResumeSimulation 참고), 여기서 미리 한 번 알려주지
            // 않으면 커튼이 걷혀 실제 캐릭터가 이미 보이는 뒤에야 유령이 뒤늦게 나타나 어색해 보였다.
            NotifyPendingReinforcements();
        }

        // BattleManager.ResumeSimulation()이 IPausableBattleSimulation으로 캐스팅해 호출한다. 이
        // 시점이 곧 "전투 시작"이라(커튼이 완전히 걷힌 뒤) 여기서부터 Field 배치 활동 중 Adding이 흐른다. 저장소의 프레임 갱신은
        // 멈춰 두고 RunTick이 틱마다 직접 진행시킨다(설계 162 §6.4) - Moving은 전투가 끝날 때까지 멈춰 있다(기획 20번 §3.3).
        public void ResumeSimulation()
        {
            paused = false;
            fieldActivityRepository?.PauseAll();
        }

        // 결과 정리 마무리에서 이동 뷰로 전환할 때(FinishStep). 다음 전투는 Evaluate가 새 루프를 만든다.
        public void StopSimulation() => simulation = null;

        private void Update() => AdvanceFrame(Time.deltaTime, BattleTickClock.LimitFor(Time.timeScale));

        /// <summary>화면 한 프레임 - 경과 시간만큼 고정 틱을 돌린다(설계 162 §5.2). 테스트가 프레임 간격을 정해 부른다.</summary>
        internal void AdvanceFrame(float elapsed, int maxTicks = BattleTickClock.MaxTicksPerFrame)
        {
            if (simulation == null || paused) return;

            simulation.Clock.Run(elapsed, runTick ??= RunTick, maxTicks);
            if (simulation != null && !resultReported) NotifyPendingReinforcements();
        }

        // 결과 확정 뒤에도 이동 뷰 전환(StopSimulation)까지 돈다 - 루프가 캐릭터 행동을 멈추고 투사체만 피해 없이 날린다(EndCombat).
        // 결과 통지가 전투를 정지·교체할 수 있어, 같은 전투가 계속되는지 돌려준다.
        private bool RunTick()
        {
            var current = simulation;
            if (!resultReported) fieldActivityRepository?.AdvanceAdding(BattleTickClock.TickSeconds);
            current.Tick(BattleTickClock.TickSeconds);
            if (!resultReported)
            {
                if (current.IsEnemyWiped) Report(BattleOutcome.Victory);
                else if (current.IsDefeated) Report(BattleOutcome.Defeat);
            }
            return simulation == current && !paused;
        }

        // 전투 중(정비창 UI를 열 수 없는 상태)에도 "곧 합류할 아군"을 알 수 있게, 매 프레임 진행 중인
        // Adding 활동 전부를 세계 좌표로 환산해 넘긴다(사용자 확정 2026-09-05, 기획 20번 §1 원안의
        // "정비창 UI 안에서만 표시"보다 넓은 범위 - 설계 25번 §6.3). 마차/시설은 애초에 전투 중
        // 합류를 지원하지 않으므로(BuildSingleAlly가 Character만 다룸, §6.1) 제외한다.
        private void NotifyPendingReinforcements()
        {
            if (fieldActivityRepository == null || formationReader == null || !formationReader.TryLoadCurrent(out var layout))
            {
                OnPendingReinforcementsChanged?.Invoke(Array.Empty<PendingReinforcementInfo>());
                return;
            }

            var pending = new List<PendingReinforcementInfo>();
            foreach (var activity in fieldActivityRepository.ActiveActivities)
            {
                if (activity.Kind != FormationActivityKind.Adding) continue;

                var rosterUnit = FindRosterUnit(activity.UnitId);
                if (rosterUnit == null || rosterUnit.Kind != FormationUnitKind.Character) continue;

                var column = activity.TargetSlotIndex % layout.ColumnCount;
                var row = activity.TargetSlotIndex / layout.ColumnCount;
                var position = FieldPositionLayout.ComputeAllyPosition(column, row, ComputeExtent(layout));
                pending.Add(new PendingReinforcementInfo(activity.UnitId, position, activity.RequiredSeconds - activity.ElapsedSeconds));
            }
            OnPendingReinforcementsChanged?.Invoke(pending);
        }

        private void Report(BattleOutcome outcome)
        {
            resultReported = true;
            simulation.EndCombat();
            SyncRosterConditionFromBattle();
            // 전투가 끝나는 순간 Adding도 다시 일시정지한다(기획 20번 §3.2 "전투 종료 시 타이머 재중단") -
            // 이후 결과 정리 플로우의 마무리 단계(FinishStep)가 승리/도주는 ResumeAll()로, 패배(도주
            // 제외)는 ForceCompleteAll()로 마무리한다(설계 25번 §8.3/§8.4, 설계 79번 §6).
            fieldActivityRepository?.PauseAll();
            // 전투 종료 즉시 유령 표시를 지운다 - 다음 전투 시작(Present())까지 화면에 남아있지 않게 한다.
            OnPendingReinforcementsChanged?.Invoke(Array.Empty<PendingReinforcementInfo>());
            // 패배 원인·화물 보고서를 함께 넘긴다 - 저장소 반영은 결과 판정 뒤 정산이 한 번에 한다(설계 79번 §4.2·§15-2).
            var defeatCause = outcome == BattleOutcome.Defeat ? simulation.DefeatCause : BattleDefeatCause.None;
            onResult(new BattleResult(outcome, defeatCause, cargoLedger?.BuildReport() ?? BattleCargoReport.Empty, BuildProtectedUnitRecords(), currentEnemyType));
        }

        // 전투 중 Field 배치 타이머가 완료됐을 때 호출된다(IFieldFormationActivityRepository.OnActivityCompleted
        // 구독, 설계 25번 §6.1). 전투 중이 아니거나(simulation==null/paused) Moving 활동이면 아무 것도
        // 하지 않는다 - 로스터/레이아웃 반영은 이미 저장소의 Complete()가 끝냈으므로, 다음 전투의
        // BuildAllies()가 자연히 그 슬롯을 읽어간다.
        private void HandleFieldActivityCompleted(FormationActivity activity)
        {
            if (simulation == null || paused || resultReported || activity.Kind != FormationActivityKind.Adding) return;
            if (formationReader == null || !formationReader.TryLoadCurrent(out var layout)) return;

            var newAlly = BuildSingleAlly(layout, activity.TargetSlotIndex);
            if (newAlly == null) return;

            simulation.RegisterAdditionalUnit(newAlly, isAlly: true);
            allyUnitIds.Add((activity.UnitId, newAlly));
            OnAllySpawnedMidBattle?.Invoke(newAlly);
        }

        // 전투가 끝난 시점(승/패 확정)의 아군 최종 상태를 로스터 저장소에 되돌려 쓴다(설계 15번 §3b).
        // 사망 여부는 IsAlive(도주/이탈 포함)가 아니라 CurrentHp<=0f로 직접 판정한다 - 도주 등은
        // 사망이 아니라 HP만 유지해야 한다(기획 13번 §5/§6).
        private void SyncRosterConditionFromBattle()
        {
            if (unitConditionRepository == null) return;

            foreach (var (unitId, unit) in allyUnitIds)
            {
                unitConditionRepository.ApplyBattleResult(unitId, unit.CurrentHp, died: unit.CurrentHp <= 0f);
            }
        }

        // 마차·시설 종료 상태(설계 91번 §4.2) - 저장은 정산이 한다. Id 없는 보호 대상(테스트 경로)은 저장할 개체가 없어 뺀다.
        private List<ProtectedUnitRecord> BuildProtectedUnitRecords()
        {
            var records = new List<ProtectedUnitRecord>(battleProtectedUnits.Count);
            foreach (var unit in battleProtectedUnits)
            {
                if (string.IsNullOrEmpty(unit.UnitId)) continue;
                records.Add(new ProtectedUnitRecord(unit.UnitId, unit.Kind, unit.CurrentHp, !unit.IsAlive));
            }
            return records;
        }

        private BattleSimulationLoop BuildSimulation()
        {
            // 전투마다 새로 채운다(설계 15번 §3b) - 이전 전투의 매핑이 남아있으면 이번 전투 종료 시
            // 그 유닛들에게도 잘못된 결과를 되돌려 쓰게 된다.
            allyUnitIds.Clear();

            // hasLayout을 별도 변수로 옮겨 담으면 컴파일러의 확정 대입 분석이 layout과의 연결을
            // 추적하지 못해(CS0165) layout을 먼저 null로 초기화해둬야 한다.
            FormationLayout layout = null;
            var hasLayout = formationReader != null && formationReader.TryLoadCurrent(out layout);
            // 배치가 없을 때(hasLayout=false) 스폰 반지름/도주 이탈 거리를 계산할 기준 대열 범위 -
            // 아군이 없으면 어차피 즉시 패배하므로 정확한 값이 중요하지 않지만, 계산 자체는 항상
            // 유효한 범위를 필요로 한다. 빈 기본 판이면 기준 칸 1칸짜리 범위가 된다.
            var extent = ComputeExtent(hasLayout ? layout : FormationLayout.CreateDefault());
            var spawnCenter = FieldGeometry.ComputeSpawnPoint(spawnSelector.SelectSpawnPointIndex(), extent);
            var enemyMorale = new PartyMorale();
            var spawnRadius = FieldGeometry.ComputeSpawnRadius(extent);

            // 진영 공용 협력 객체를 필드로 채운다(설계 25번 §6.1) - 전투 중간에 Field 배치 타이머가
            // 완료돼 새 아군이 늦게 합류할 때(HandleFieldActivityCompleted) BuildSimulation() 스코프
            // 밖에서도 이번 전투와 같은 인스턴스를 재사용해야 하기 때문이다(안 그러면 새로 합류한
            // 유닛이 이미 싸우던 유닛과 다른 사기/방진 조율자를 갖게 된다 - BattleTestSimulationRule이
            // 같은 이유로 이미 필드 캐싱을 쓰는 것과 동일 패턴).
            midBattleFleeTravelDistance = FieldGeometry.ComputeFleeTravelDistance(extent);
            midBattleAllyMorale = new PartyMorale(); // 전투마다 새로 시작
            // tacticsReader가 없으면(인스톨러 미실행 등) 방향성 지시 없이 기존 동작으로 자연히
            // 폴백한다 - null을 넘기면 UnitTacticsBehaviors도 null이 되어 BattleCharacterUnit이
            // 적 유닛과 같은 경로(TickEngageWithoutTactics)를 탄다.
            midBattleTacticsProfileResolver = tacticsReader != null
                ? new UnitTacticsProfileResolver(tacticsReader, roleGroupMap)
                : null;
            midBattleStandardActivityRadius = FieldGeometry.ComputeStandardActivityRadius(extent);
            midBattleFieldRadius = FieldGeometry.ComputeFieldRadius(extent);
            // 사기 파동 조율자(Docs/설계/14번 §6) - fieldRadius가 있어야 소멸 조건을 계산할 수 있어
            // 그 직후 생성한다. PartyMorale과 마찬가지로 진영별 인스턴스, 전투마다 새로 시작.
            midBattleAllyWaveCoordinator = new MoraleWaveCoordinator(midBattleFieldRadius);
            var enemyWaveCoordinator = new MoraleWaveCoordinator(midBattleFieldRadius);
            // tacticsReader가 없으면 방향성 지시 자체가 비활성화되므로 파티 추적 설정을 읽을 수 없다 -
            // 이때는 어차피 Blocking 전열 후보가 하나도 없어(모든 RoleGroup이 null) 어떤 프리셋을
            // 넘기든 무해하다(기본값 OffensiveJudgment로 대체). BuildAllies보다 먼저 만들어야
            // BlockingPositioningStrategy(Docs/설계/12번 §12.12 7단계)에 주입할 수 있다.
            var partyPursuitPreset = tacticsReader?.GetPartySettings().Pursuit ?? "OffensiveJudgment";
            midBattleFrontlineCoordinator = new FrontlineFormationCoordinator(midBattleStandardActivityRadius, partyPursuitPreset);
            // 포위(Surround) 조율자(Docs/설계/12번 §13.3′) - frontlineCoordinator와 같은 이유로
            // BuildAllies보다 먼저 생성해야 SurroundPositioningStrategy에 주입할 수 있다. 군집화
            // 알고리즘 재사용을 위해 frontlineCoordinator 참조가 필요하다(§13.3′ "로직 공유").
            midBattleRangedSurroundCoordinator = new RangedSurroundCoordinator(midBattleStandardActivityRadius, midBattleFrontlineCoordinator);

            // 장애물은 캐릭터보다 먼저 있어야 생성자에 넘길 수 있다(설계 72번 §5) - 그래서 마차·시설을 아군·적보다 먼저 만든다.
            var protectedPlacements = hasLayout ? BuildProtectedPlacements(layout) : new List<ProtectedPlacement>();
            midBattleObstacleNavigator = BattleObstacleField.Create(protectedPlacements);
            // 투사체도 유닛 생성자에 넘겨야 해서 아군·적보다 먼저 만든다(설계 128 §5.4). 전투 중 증원도 같은 인스턴스를 쓴다.
            midBattleProjectiles = new BattleProjectileSystem(damageFormula);
            midBattleCrowd = new UnitCrowd();

            var allies = hasLayout ? BuildAllies(layout) : new List<IBattleCombatant>();
            var enemies = BuildEnemies(spawnCenter, enemyMorale, enemyWaveCoordinator, midBattleFleeTravelDistance);
            var protectedUnits = protectedPlacements.Select(placement => placement.Unit).ToList();
            battleProtectedUnits.Clear();
            battleProtectedUnits.AddRange(protectedUnits);

            // 화물 원장은 전투 시작 시점 적재 상태의 스냅샷으로 만든다(설계 79번 §3.2). 마차 피격·파괴 구독은 루프보다 먼저
            // 걸어도 순서 문제가 없다 - 원장은 루프의 생존 카운터와 독립이다. 잔해 목록은 루프가 매 틱 적 표적 후보에 더한다.
            cargoLedger = new BattleCargoLedger(tradeGoodsReader?.Items ?? (IEnumerable<InventoryItemInstance>)Array.Empty<InventoryItemInstance>(), () => UnityEngine.Random.value);
            foreach (var unit in protectedUnits) cargoLedger.RegisterWagon(unit);

            return new BattleSimulationLoop(allies, enemies, protectedUnits, midBattleFieldRadius, spawnRadius, midBattleFrontlineCoordinator, midBattleRangedSurroundCoordinator, midBattleAllyWaveCoordinator, enemyWaveCoordinator, cargoLedger.WreckTargets, midBattleProjectiles, midBattleCrowd);
        }

        private List<IBattleCombatant> BuildAllies(FormationLayout layout)
        {
            var allies = new List<IBattleCombatant>();

            for (var slotIndex = 0; slotIndex < layout.SlotCount; slotIndex++)
            {
                var unit = BuildSingleAlly(layout, slotIndex);
                if (unit != null) allies.Add(unit);
            }
            return allies;
        }

        // 슬롯 하나를 BattleCharacterUnit 하나로 변환한다(설계 25번 §6.1) - BuildAllies()의 초기
        // 구성과 HandleFieldActivityCompleted()의 전투 중 늦은 합류가 이 메서드를 공유한다. 진영
        // 공용 협력 객체는 BuildSimulation()이 채워둔 midBattleXxx 필드를 그대로 참조한다.
        private BattleCharacterUnit BuildSingleAlly(FormationLayout layout, int slotIndex)
        {
            var unitId = layout.GetUnitId(slotIndex);
            if (unitId == null) return null;

            var rosterUnit = FindRosterUnit(unitId);
            if (rosterUnit == null || rosterUnit.Kind != FormationUnitKind.Character) return null;

            // 사망한 개체는 그 상행 동안 배치 불가라 정상 흐름에선 정비창 팔레트가 이미 막지만
            // (기획 13번 §6, 설계 16번), 방어적으로 한 번 더 확인한다.
            if (unitConditionRepository != null && unitConditionRepository.IsDead(unitId)) return null;

            // 스탯은 캐릭터 Id로 조회한다(Docs/설계/54번 §5) - 캐릭터 정보가 없는 Character(로스터 구현체가
            // IMercenaryUnit이 아닌 경우)는 예전처럼 직업 기본값(Warrior)으로 대신할 수 없어 전투에서 제외하고 경고한다.
            if (rosterUnit is not IMercenaryUnit mercenaryUnit)
            {
                Debug.LogWarning($"로스터 유닛 '{unitId}'가 {nameof(IMercenaryUnit)}이 아니라 캐릭터 스탯을 알 수 없어 전투에서 제외한다.");
                return null;
            }
            var mercenaryClass = mercenaryUnit.Class;

            var column = slotIndex % layout.ColumnCount;
            var row = slotIndex / layout.ColumnCount;
            var position = ComputeAllyPositionForSlot(layout, unitId, column, row);
            var stats = statProvider.GetStats(mercenaryUnit.CharacterId);

            // 저장된 HP가 있으면(상행 중 이전 전투에서 입은 피해) 이번 전투의 시작 체력으로 쓴다 -
            // 만피(stats.MaxHp)는 캐릭터 테이블 고정값 그대로 두고 건드리지 않는다(설계 23번 §1/§2,
            // 기획 18번). 체력 게이지바가 항상 풀피로 보이던 문제(만피 자체가 저장값으로 재정의됨)의
            // 정정.
            float? startingHp = null;
            if (unitConditionRepository != null && unitConditionRepository.TryGetCurrentHp(unitId, out var savedHp))
            {
                startingHp = savedHp;
            }

            // 배치 슬롯 좌표(position)가 곧 방향성 지시의 HomePosition이다 - "정비창 슬롯 좌표"라는
            // 같은 개념을 두 번 계산하지 않는다.
            UnitTacticsBehaviors tacticsBehaviors = null;
            if (midBattleTacticsProfileResolver != null)
            {
                var profile = midBattleTacticsProfileResolver.Resolve(mercenaryClass, position);
                tacticsBehaviors = UnitTacticsBehaviorsFactory.Build(profile, midBattleStandardActivityRadius, midBattleFieldRadius, spatialQuery, midBattleFrontlineCoordinator, midBattleRangedSurroundCoordinator);
            }

            // 그림·타격 값은 배틀 테스트와 같은 인자로 넘긴다(설계 129 §3 "실제 전투 규칙") - 그림 있는 직업은 타격 프레임 피해·공격 중 이동 정지(설계 124·125).
            var art = ArtSource.Find(mercenaryClass);
            // 그림 없는 직업(방패병)은 유닛 시각 정의의 그림 대체 도형 × 진영 색(설계 130 §6.4) - 정비창과 같은 모양.
            var characterUnit = new BattleCharacterUnit(position, isAlly: true, stats, damageFormula, midBattleAllyMorale, midBattleAllyWaveCoordinator, spatialQuery, midBattleFleeTravelDistance, tacticsBehaviors, startingHp: startingHp, obstacleNavigator: midBattleObstacleNavigator,
                icon: ArtSource.ArtPlaceholderOf(mercenaryClass), art: art, attackTiming: ArtSource.ReadTiming(mercenaryClass, art.Controller), projectileLauncher: midBattleProjectiles,
                canDie: mortalityReader == null || mortalityReader.CanDie(mercenaryUnit.CharacterId), crowd: midBattleCrowd);
            allyUnitIds.Add((unitId, characterUnit));
            return characterUnit;
        }

        // 이동 중(설계 25번 §3.3) 인카운터로 중단된 유닛은 슬롯 좌표가 아니라 회피 경로
        // (PathSlotIndices) 위의 보간 위치에서 전투를 시작한다(기획 20번 §3.3, 설계 25번 §7). 출발/
        // 도착 두 점만 Lerp하면 경로가 장애물을 피해 굴곡질 때 중단 지점이 실제 경로에서 벗어나
        // 인접한 다른 유닛의 슬롯 위치와 겹쳐 소환되는 버그(실전 검증 2026-09-07)가 있었다 - 정비창
        // UI의 이동 아이콘과 같은 보간 수학(FormationPathInterpolation)을 전장 좌표계로 공유해
        // 해결한다. 진행 중인 이동이 없으면(가장 흔한 경우) 기존 슬롯 좌표를 그대로 쓴다.
        private Vector2 ComputeAllyPositionForSlot(FormationLayout layout, string unitId, int column, int row)
        {
            var extent = ComputeExtent(layout);
            if (fieldActivityRepository != null && fieldActivityRepository.TryGetActivity(unitId, out var activity)
                && activity.Kind == FormationActivityKind.Moving && activity.PathSlotIndices.Count > 0)
            {
                var waypoints = new List<Vector2>(activity.PathSlotIndices.Count);
                foreach (var slotIndex in activity.PathSlotIndices)
                {
                    waypoints.Add(FieldPositionLayout.ComputeAllyPosition(slotIndex % layout.ColumnCount, slotIndex / layout.ColumnCount, extent));
                }
                // 도착 고스트로 중도 수정된 이동은 부분 구간(연속 좌표)을 가질 수 있다(기획 21번,
                // 설계 26번 §2) - UI 쪽(FormationGridView.BuildWaypoints)과 동일하게 반영해야 인카운터
                // 중단 지점이 화면에 보이던 위치와 어긋나지 않는다. 대각선 구간(√2배, 설계 26번 §10)이
                // 섞일 수 있어 균등 보간이 아니라 구간별 실제 비용 배열로 보간한다.
                FormationPathInterpolation.ApplyPartialSegment(waypoints, activity.PartialSegmentIndex, activity.PartialSegmentWeight);
                var weights = FormationPathFinder.ComputeSegmentWeights(activity.PathSlotIndices, layout.ColumnCount, activity.PartialSegmentIndex, activity.PartialSegmentWeight);
                return FormationPathInterpolation.Evaluate(waypoints, activity.Progress01, weights);
            }

            return FieldPositionLayout.ComputeAllyPosition(column, row, extent);
        }

        // 전투로 옮길 대열 범위(Docs/설계/60번 §7.2, §11-4) - 중심은 마차들의 중심값, 반폭은 그 중심에서 대열 영역 경계 상자
        // 가장자리까지. 외곽 판(50 × 50) 전체를 쓰면 대형이 판 중앙 기준으로 치우치고 반경이 과하게 커진다.
        private FormationExtent ComputeExtent(FormationLayout layout) => FormationArea.Compute(layout, FindRosterUnit).ToExtent();

        private List<IBattleCombatant> BuildEnemies(Vector2 spawnCenter, PartyMorale enemyMorale, MoraleWaveCoordinator enemyWaveCoordinator, float fleeTravelDistance)
        {
            var composition = enemyProvider.GetEncounterComposition();
            currentEnemyType = composition.Count > 0 ? composition[0].EnemyType : null; // 전투마다 한 종류 - 결과에 실어 퀘스트가 거른다(설계 107번 §6.1)
            return composition
                .Select(enemyStats => (IBattleCombatant)CreateEnemy(enemyStats, spawnCenter, enemyMorale, enemyWaveCoordinator, fleeTravelDistance))
                .ToList();
        }

        // 적도 적 타입 문자열로 그림을 찾는다(약탈자 = "Marauder", 설계 124 §5.2). 그림·타격 시점만 유닛마다 뽑은 외형 이름으로 찾고
        // 나머지는 적 타입 그대로다(설계 150) - 그림 없는 타입은 그림 대체 도형(설계 130)·즉시 피해 그대로.
        private BattleCharacterUnit CreateEnemy(BattleUnitStats enemyStats, Vector2 spawnCenter, PartyMorale enemyMorale, MoraleWaveCoordinator enemyWaveCoordinator, float fleeTravelDistance)
        {
            var artKind = ArtSource.PickArtKind(enemyStats.EnemyType);
            var art = ArtSource.Find(artKind);
            return new BattleCharacterUnit(
                spawnCenter, isAlly: false, enemyStats, damageFormula, enemyMorale, enemyWaveCoordinator, spatialQuery, fleeTravelDistance,
                icon: ArtSource.ArtPlaceholderOf(enemyStats.EnemyType), obstacleNavigator: midBattleObstacleNavigator,
                art: art, attackTiming: ArtSource.ReadTiming(artKind, art.Controller), projectileLauncher: midBattleProjectiles, crowd: midBattleCrowd);
        }

        public void CollectExpectedUnits(List<IReadOnlyList<UnitCombatArt>> into)
        {
            if (formationReader != null && formationReader.TryLoadCurrent(out var layout))
            {
                for (var slotIndex = 0; slotIndex < layout.SlotCount; slotIndex++)
                {
                    var unitId = layout.GetUnitId(slotIndex);
                    if (unitId == null || FindRosterUnit(unitId) is not IMercenaryUnit { Kind: FormationUnitKind.Character } mercenary) continue;
                    if (unitConditionRepository != null && unitConditionRepository.IsDead(unitId)) continue;
                    into.Add(new[] { ArtSource.Find(mercenary.Class) });
                }
            }

            if (enemyEncounterCompositionTable == null) return;
            var enemyArts = new List<UnitCombatArt>();
            var enemyCount = 0;
            foreach (var entry in enemyEncounterCompositionTable.Entries)
            {
                enemyCount = Mathf.Max(enemyCount, entry.CountMax);
                foreach (var kind in ArtSource.ArtKindsOf(entry.EnemyType)) enemyArts.Add(ArtSource.Find(kind));
            }
            for (var i = 0; i < enemyCount; i++) into.Add(enemyArts);
        }

        // 칸(열·행)을 함께 돌려준다 - 장애물 묶음을 칸 8방향 이웃으로 판정한다(설계 72번 §3.2).
        private List<ProtectedPlacement> BuildProtectedPlacements(FormationLayout layout)
        {
            var result = new List<ProtectedPlacement>();
            var extent = ComputeExtent(layout);
            for (var slotIndex = 0; slotIndex < layout.SlotCount; slotIndex++)
            {
                var unitId = layout.GetUnitId(slotIndex);
                if (unitId == null) continue;

                var rosterUnit = FindRosterUnit(unitId);
                if (rosterUnit == null || rosterUnit.Kind == FormationUnitKind.Character) continue;

                var column = slotIndex % layout.ColumnCount;
                var row = slotIndex / layout.ColumnCount;
                var position = FieldPositionLayout.ComputeAllyPosition(column, row, extent);
                var kind = rosterUnit.Kind == FormationUnitKind.Wagon ? ProtectedUnitKind.Wagon : ProtectedUnitKind.Facility;
                // 로스터 Id = 화물 섹션 Id(설계 64번 §3.2) - 화물 원장이 이 마차의 적재 물품을 찾는 키다.
                // 최대치는 테이블, 시작값은 저장된 현재값(설계 91번 §4.1). 기록이 없으면 지금처럼 상수 최대치로 꽉 찬 채.
                var maxHp = ProtectedUnitTuning.MaxHp;
                float? startingHp = null;
                if (durabilityReader != null && durabilityReader.TryGet(unitId, out var current, out var max))
                {
                    maxHp = max;
                    startingHp = current;
                }
                // 마차·시설 몸 = 그림 자리 - 아이콘 에셋이 아니라 그림 대체 도형 × 진영 색(설계 130 §6.4).
                var unit = new BattleProtectedUnit(position, maxHp, ArtSource.ArtPlaceholderOf(UnitVisualKey.Of(rosterUnit)), ProtectedUnitTuning.BodySize * 0.5f, kind, unitId, startingHp);
                result.Add(new ProtectedPlacement(unit, column, row));
            }
            return result;
        }

        // 슬롯의 unitId가 실제로 어떤 유닛(종류/직업)인지는 로스터를 순회해야 알 수 있다(FormationLayout
        // 자체엔 그 정보가 없다). 로스터가 커지면 Dictionary 캐싱으로 바꿀 대상.
        private IFormationUnit FindRosterUnit(string unitId)
        {
            if (rosterProvider == null) return null;

            foreach (var unit in rosterProvider.GetRoster())
            {
                if (unit.Id == unitId) return unit;
            }
            return null;
        }
    }
}
