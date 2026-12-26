using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 중에만 존재하는 순수 데이터+행동 객체 - Unity 생명주기가 필요 없어 MonoBehaviour가 아니다.
    /// Docs/기획/시스템/08-2026-09-01-전투_해석로직_기획.md §5.1(최근접 타겟팅)·§5.1-1(재탐색 조건 확장)·§5.2(이동-공격
    /// 사이클)·§7.1~§7.3(사기 동기화·도주)을 구현한다. 타겟 고정(살아있는 타겟이 있는 동안 재탐색하지
    /// 않음)은 매 프레임 O(n) 재탐색을 피하기 위한 의도된 선택이라, "가장 가까운 적"이 엄밀히는 "타겟
    /// 획득 시점 기준 최근접"으로 완화되어 적용된다 - 단, 사거리 밖에서(접근 중) 피격당하면 예외적으로
    /// 재탐색하고(retargetRequested, Docs/설계/06번 §10-9), 접근 중 사거리 안에 동급 이상인 적이 있으면 바꾼다(RefreshTarget, 설계 163). 공간 탐색(최근접 타겟·근접 반발)은
    /// IUnitSpatialQuery에 위임한다 - 전투 규모가 커져 탐색 방식을 공간 분할로 바꿔도 이 클래스는
    /// 무변경이다(OCP).
    ///
    /// 방향성 지시(Docs/설계/12번)는 tacticsBehaviors가 null이 아닐 때만 적용된다 - 이번 설계는
    /// 아군에만 적용되고(§0), 적 유닛은 tacticsBehaviors를 null로 받아 기존 동작(TickEngageWithoutTactics)
    /// 을 그대로 유지한다. 두 경로를 분리한 이유는 적 진영 동작을 절대 건드리지 않기 위함이다.
    /// </summary>
    public class BattleCharacterUnit : IBattleCombatant
    {
        // Returning 상태 종료(배치 위치 도착) 판정 허용 오차.
        private const float ReturnArrivalDistance = 0.5f;
        // 다른 유닛이 배치 위치를 차지하고 있으면 밀어내기 때문에 위 거리까지 들어갈 수 없다 - 이 안에서 도착으로 본다(설계 161 §5.3). 둘러싸여 들어갈 틈이 없을 때도 복귀를 끝낸다. 복귀가 끝나야 다시 교전한다.
        private const float OccupiedReturnArrivalDistance = 1.5f;

        public Vector2 Position { get; private set; }
        public Vector2 PreviousPosition { get; private set; }
        public void CapturePreviousPosition() => PreviousPosition = Position;
        public bool IsAlly { get; }
        // hasLeftBattle이 true가 되면(도주 완료) 더 이상 전투 참가자가 아니다 - HP는 남아있어도 IsAlive는 false.
        public bool IsAlive => currentHp > 0f && !hasLeftBattle;
        public bool IsFleeing => isFleeing;
        public Vector2 FleeVelocity => fleeDirection * EffectiveMoveSpeed;
        // 사기 고사기 버프(기획 08번 §7.5, 설계 14번 §9.1) - 이동속도 버프는 EffectiveMoveSpeed로 모아
        // MoveToward/TickFlee/FleeVelocity가 전부 같은 값을 참조하게 한다(DRY).
        public float Defense => stats.Defense * DefenseMoraleMultiplier;
        public float Attack => stats.Attack;
        public float Range => stats.Range;
        public float MaxHp => stats.MaxHp;
        public float CurrentHp => currentHp;
        // 방진 형성 로직(Docs/기획/시스템/12번 §3.2)이 "인식한 적이 보호대상을 타겟팅 중인지" 판정해야 해서
        // 노출 - 타겟이 없으면 null.
        public IDamageable CurrentTarget => target;
        // 방진 형성 로직(Docs/설계/12번 §12.3)이 보호대상 후보군 판정에 써야 해서 노출 - 방향성
        // 지시 미적용 유닛(적)은 tacticsBehaviors가 null이라 자연히 null(N/A)이 된다.
        public string RoleGroup => tacticsBehaviors?.RoleGroup;
        // 방진 형성 로직(Docs/설계/12번 §12.4)이 "Blocking 전열 유닛"을 식별해야 해서 노출.
        public string Positioning => tacticsBehaviors?.Positioning;
        public bool IsHealer => tacticsBehaviors?.Healer != null;
        // 방진 형성 로직(Docs/설계/12번 §12.4)이 코디네이터 Update 시점(이 유닛의 이번 틱 Tick 전)에
        // 읽어야 해서 노출 - TickAndGetRecognized를 또 호출하지 않도록 스냅샷만 전달한다.
        public IReadOnlyCollection<IDamageable> RecognizedEnemies => tacticsBehaviors?.RecognitionTracker.RecognizedSnapshot ?? Array.Empty<IDamageable>();
        // 디버깅 전용(Assets/Scripts/Core/Debug/Battle/BattleMoveTargetGizmoView) - IBattleCombatant.
        // DebugMoveTarget 참고. 삭제 시 이 필드/프로퍼티와 아래 대입 4곳(MoveTowardTacticalDestination/
        // TickEngageWithoutTactics/TickReturning/MoveToward)만 지우면 된다 - 다른 로직은 이 값을 읽지 않는다.
        public Vector2? DebugMoveTarget => debugMoveTarget;
        private Vector2? debugMoveTarget;
        // 아군은 아직 직업별 팔레트 아이콘(사각형/오각형/육각형)을 전투 뷰에 재사용하지 않아(이번
        // 요청 범위 밖) 항상 null로 생성된다 - 뷰는 null이면 기존 단색 도형으로 대체한다. 적은
        // 타입 구분용 도형(약탈자/괴수/적대자)이 채워져 들어온다(LiveBattleSimulationRule 참고).
        public Sprite Icon => icon;
        public UnitCombatArt Art { get; }
        public bool IsRanged { get; }
        public event Action OnDied;
        public event Action OnFled;
        public event Action<float> OnDamaged;
        public event Action<IDamageable> OnAttacked;
        // 공격 동작 시작(설계 124 §5.1) - 화면이 공격 클립을 재생하는 신호. 피해는 타격 지연 뒤 OnAttacked 시점에 들어간다.
        public event Action<IDamageable> OnAttackStarted;
        // 공격 중 도주로 예비 동작이 취소됨(설계 125 §5.1) - 화면이 공격 그림을 끊고 이동 그림으로 바꾸는 신호.
        public event Action OnAttackCanceled;

        private readonly BattleUnitStats stats;
        private readonly IDamageFormula damageFormula;
        private readonly PartyMorale partyMorale;
        // partyMorale과 항상 짝을 이뤄 주입된다(같은 진영의 사기 파동 발신처, 기획 §7.3/설계 14번 §6).
        private readonly MoraleWaveCoordinator waveCoordinator;
        private readonly IUnitSpatialQuery spatialQuery;
        private readonly Sprite icon;
        // 대형 크기(스폰 반지름)에 연동되어 전투마다 달라진다 - BattleFieldLayout.ComputeFleeTravelDistance
        // 참고. 전투 시작 시점에 한 번 계산해 전달받고, 도주 중에는 값이 바뀌지 않는다.
        private readonly float fleeTravelDistance;
        // null이면 방향성 지시 미적용(적 유닛) - TickEngageWithoutTactics로 분기(Docs/설계/12번 §0).
        private readonly UnitTacticsBehaviors tacticsBehaviors;
        // 마차·시설 회피(Docs/설계/72번) - 장애물 없는 전투(배틀 테스트 등)는 NullObstacleNavigator라 기존 직선 이동 그대로.
        private readonly IObstacleNavigator obstacleNavigator;
        // 원거리 타격을 투사체로 쏘는 창구(설계 128 §5.3). null이면 원거리여도 즉시 피해 - 배치 미리보기 유닛·기존 테스트. 실제 전투는 두 전투 규칙이 항상 넘긴다.
        private readonly IProjectileLauncher projectileLauncher;
        // 사망 불가 캐릭터(기획 156 §3.4)는 false - HP가 1 아래로 내려가지 않고, 1이 되면 강제 도주한다.
        private readonly bool canDie;
        private const float UndyingMinHp = 1f;
        // 장애물을 지날 때까지 같은 쪽으로 돌기 위한 좌우 결정(기획 71번 §4-5).
        private ObstacleAvoidanceState avoidanceState;
        // 전투 유닛끼리의 밀어내기·옆 돌기(설계 161). 미리보기 유닛·단독 테스트는 NullUnitCrowd.
        private readonly IUnitCrowd crowd;
        private UnitCrowdAvoidanceState crowdState;

        private float currentHp;
        private float unitMorale = MoraleTuning.Initial;
        // 파동으로만 갱신되는 개인 목표치(기획 §7.4) - UnitMorale이 매초 이 값을 향해 다가간다.
        // PartyMorale을 더 이상 직접 참조하지 않는다.
        private float personalTargetMorale = MoraleTuning.Initial;
        // 이번 프레임의 targets(Tick 인자)를 캐시해 둔다 - TryRollFleeCheck가 TakeDamage/ReceiveMoraleWave
        // 처럼 Tick 바깥에서도 호출돼 ComputeFleeDirection에 넘길 targets가 필요하기 때문(설계 14번 §9.5).
        private IReadOnlyList<IDamageable> currentTargets = Array.Empty<IDamageable>();
        // 도주 "결정" 시점(붕괴 확률 판정에 당첨된 순간)의 위치 - 도주 완료 시점이 아니라 이 위치가
        // 사기 파동의 중심 좌표로 쓰인다(기획 §7.6, 설계 14번 §13-2 - 디버그 전용 아님).
        private Vector2 fleeDecisionPosition;
        private bool isFleeing;
        private bool hasLeftBattle;
        private float fledDistance;
        private Vector2 fleeDirection;
        private IDamageable target;
        // 타겟이 사거리 밖(접근 중)인 상태에서 피격당하면 세팅된다 - 다음 Tick 진입 시 재탐색 분기가
        // 소비한다(기획 08번 §5.1-1, 설계 06번 §10-9). "누구로" 재탐색할지는 그대로, "언제"만 이 플래그로
        // 하나 더 열어준다.
        private bool retargetRequested;
        // 접근 중 옆의 적으로 바꿀 시점(설계 163). 순번은 루프가 유닛을 등록한 뒤에야 알 수 있어 첫 교전 틱에 만든다.
        private TargetRefreshState? targetRefresh;
        private readonly List<IDamageable> inRangeBuffer = new();
        private float attackCooldown;
        // 공격 시작부터 피해까지의 시간 = 공격 클립의 타격 프레임 전까지 시간(설계 124 §4 A안). 화면과 같은 데이터에서 계산해
        // 칼이 닿는 프레임에 피해가 들어간다. 그림 없는 유닛은 0이라 기존처럼 같은 틱에 피해.
        private readonly float attackHitDelay;
        // 예비 동작 중인 타격 - 시작 시점 대상을 따로 들고 있어, 그사이 유닛이 대상을 바꿔도 원래 대상에 적용한다.
        private IDamageable pendingHitTarget;
        private float pendingHitRemaining;
        // 이번 틱에 타격이 실제로 들어갔는지 - 타격은 틱 앞부분에서도 해소되므로 추격 판단(ShouldDisengage)에 틱 단위로 넘긴다.
        private bool landedHitThisTick;
        // 공격 클립 전체 길이와 남은 공격 시간(설계 125 §5.1) - 남은 시간이 있는 동안 AI 이동을 멈춘다. 그림 없는 유닛은 0이라 멈추지 않는다.
        private readonly float attackDuration;
        private float attackRemaining;
        // 공격 중 도주가 결정됐을 때 모션 캔슬까지의 딜레이(기획 122 §8.7, 83ms 박자 × 3). 보류 중에는 제자리에서 공격 동작을 잇는다.
        private const float FleeMotionCancelDelay = 0.25f;
        private bool fleeHeld;
        private float fleeHoldRemaining;
        private bool IsAttacking => attackRemaining > 0f;
        // 활동 반경 밖에서 IPursuitPolicy가 트리거해 배치 위치로 복귀 중인 상태(Docs/설계/12번 §4) -
        // Fleeing보다는 낮고 통상 Engaging보다는 높은 우선순위.
        private bool isReturning;

        public BattleCharacterUnit(
            Vector2 startPosition, bool isAlly, BattleUnitStats stats, IDamageFormula damageFormula,
            PartyMorale partyMorale, MoraleWaveCoordinator waveCoordinator, IUnitSpatialQuery spatialQuery, float fleeTravelDistance,
            UnitTacticsBehaviors tacticsBehaviors = null, Sprite icon = null, float? startingHp = null,
            IObstacleNavigator obstacleNavigator = null, UnitCombatArt art = default,
            UnitAttackTiming attackTiming = default, IProjectileLauncher projectileLauncher = null, bool canDie = true, IUnitCrowd crowd = null)
        {
            this.canDie = canDie;
            Position = startPosition;
            PreviousPosition = startPosition;
            IsAlly = isAlly;
            this.stats = stats;
            this.damageFormula = damageFormula;
            this.partyMorale = partyMorale;
            this.waveCoordinator = waveCoordinator;
            this.spatialQuery = spatialQuery;
            this.fleeTravelDistance = fleeTravelDistance;
            this.tacticsBehaviors = tacticsBehaviors;
            this.icon = icon;
            Art = art;
            // 사거리는 전투 중 바뀌지 않아 생성 때 한 번 판별한다.
            IsRanged = ProjectileTuning.IsRanged(stats.Range);
            this.projectileLauncher = projectileLauncher;
            // 그림(art)은 화면 힌트로만 들고, 판정 타이밍은 값으로 따로 받는다(검진 #1).
            attackHitDelay = attackTiming.HitDelay;
            attackDuration = attackTiming.Duration;
            this.obstacleNavigator = obstacleNavigator ?? NullObstacleNavigator.Instance;
            this.crowd = crowd ?? NullUnitCrowd.Instance;
            // startingHp가 만피를 넘지 않게 방어적으로 clamp - 저장된 체력과 직업 기준 만피가
            // 항상 일치한다는 보장이 없다(설계 23번 §1, 기획 18번).
            currentHp = Mathf.Clamp(startingHp ?? stats.MaxHp, 0f, stats.MaxHp);
        }

        public void Tick(float deltaTime, IReadOnlyList<IDamageable> targets, IReadOnlyList<IBattleCombatant> sameSideUnits)
        {
            if (!IsAlive) return;

            currentTargets = targets;
            landedHitThisTick = false;
            if (attackRemaining > 0f) attackRemaining -= deltaTime;
            // 치유사는 회복할 아군이 없는 동안에도 대기시간이 흐른다 - 멈춰 두면 쉬다가 하는 첫 회복이 한 주기 늦는다. 공격 유닛은 TryAttack에서 사거리 안일 때만 줄인다.
            if (IsHealer) attackCooldown -= deltaTime;
            AdvancePendingHit(deltaTime);
            ApplyRegen(deltaTime);
            TickMorale(deltaTime);
            // 치유사는 싸울 아군이 없으면 도주한다(기획 156 §3.5) - 복귀 중이어도 판정해야 해서 상태 분기보다 먼저 본다.
            if (IsHealer && !isFleeing && !HealerTactics.HasFighter(sameSideUnits)) DecideFlee();
            if (isFleeing)
            {
                if (fleeHeld) TickFleeHold(deltaTime);
                if (!fleeHeld) TickFlee(deltaTime);
                ResolveOverlaps(deltaTime);
                return;
            }

            if (isReturning)
            {
                TickReturning(deltaTime);
                ResolveOverlaps(deltaTime);
                return;
            }

            if (IsHealer)
            {
                TickEngageAsHealer(deltaTime, targets, sameSideUnits);
            }
            else if (tacticsBehaviors != null)
            {
                TickEngageWithTactics(deltaTime, targets, sameSideUnits);
            }
            else
            {
                TickEngageWithoutTactics(deltaTime, targets);
            }

            ResolveOverlaps(deltaTime);
        }

        // 최근접 스티키 타겟팅, 사거리 밖이면 직진 접근, 안이면 공격 - 단 사거리 밖에서 피격당하면
        // retargetRequested(§5.1-1)로 재탐색하고, 접근 중에는 옆의 적으로 바꿀 수 있다(RefreshTarget, 설계 163).
        private void TickEngageWithoutTactics(float deltaTime, IReadOnlyList<IDamageable> targets)
        {
            if (target is not { IsAlive: true } || retargetRequested)
            {
                target = spatialQuery.FindNearest(Position, targets);
                retargetRequested = false;
                if (target == null) return;
                // §7.6 체크 이벤트 2 - 타겟 (재)결정 시. 못 찾은 동안은 매 틱 이 분기를 지나므로 반드시 찾은 뒤에만 판정한다.
                TryRollFleeCheck();
            }
            RefreshTarget(deltaTime, targets);

            var distance = (target.Position - Position).magnitude;
            if (distance > stats.Range)
            {
                debugMoveTarget = target.Position;
                MoveToward(target.Position, deltaTime);
            }
            else
            {
                debugMoveTarget = null;
                TryAttack(deltaTime, target);
            }
        }

        // 방향성 지시가 적용되는 아군 동작. 스티키 타겟팅은 그대로 유지한다 - 타겟이 죽었거나,
        // IPursuitPolicy가 이탈을 트리거했거나, retargetRequested(사거리 밖에서 피격, §5.1-1)일
        // 때만 재선택한다(매 틱 재선택하지 않음, Docs/설계/12번 §7 점검 이력 - 최적화). 접근 중에는 옆의 적으로
        // 바꿀 수 있다(RefreshTarget, 설계 163).
        private void TickEngageWithTactics(float deltaTime, IReadOnlyList<IDamageable> allEnemies, IReadOnlyList<IBattleCombatant> sameSideUnits)
        {
            var recognized = tacticsBehaviors.RecognitionTracker.TickAndGetRecognized(deltaTime, allEnemies, tacticsBehaviors.RadiusZone);

            if (target is not { IsAlive: true } || retargetRequested)
            {
                target = tacticsBehaviors.TargetSelector.Select(Position, recognized);
                retargetRequested = false;
                if (target == null) return;
                // §7.6 체크 이벤트 2 - 타겟 (재)결정 시. 못 찾은 동안은 매 틱 이 분기를 지나므로 반드시 찾은 뒤에만 판정한다.
                TryRollFleeCheck();
            }
            RefreshTarget(deltaTime, recognized);

            var isOutsideRadius = !tacticsBehaviors.RadiusZone.Contains(Position);
            var justLandedHit = TryAttack(deltaTime, target);
            MoveTowardTacticalDestination(deltaTime, target, sameSideUnits);

            if (tacticsBehaviors.PursuitPolicy.ShouldDisengage(deltaTime, isOutsideRadius, justLandedHit))
            {
                Disengage(recognized);
            }
        }

        // 접근 중에 옆의 적으로 대상을 바꾼다(기획 08 §5.1-2, 설계 163 §5.1). 대상이 사거리 안이면 유지한다 - 교전 중 대상이 흔들리지 않게.
        // 도주 판정(§7.6)은 하지 않는다 - 확인이 잦아 도주가 늘어난다.
        private void RefreshTarget(float deltaTime, IReadOnlyList<IDamageable> candidates)
        {
            var blocker = crowdState.Blocker is { IsAlive: true, IsFleeing: false } opponent ? opponent : null;
            crowdState.Blocker = null;
            var refresh = targetRefresh ?? TargetRefreshState.Create(crowd.GetOrder(this));
            var isCheckDue = refresh.AdvanceCheck(deltaTime);
            var distance = (target.Position - Position).magnitude;
            if (distance <= stats.Range)
            {
                refresh.ResetBlocked();
            }
            else if (!IsAttacking)
            {
                var canSwap = tacticsBehaviors is not { PursuitPolicy: { LocksTarget: true } };
                var better = canSwap && (isCheckDue || (blocker != null && IsInRange(blocker) && IsAtLeastAsGoodAsTarget(blocker))) ? FindBetterInRange(candidates) : null;
                // 몸으로 막고 있는 상대라 아직 인식하지 못했어도 공격한다.
                if (better == null && refresh.AdvanceBlocked(deltaTime, target, distance, blocker != null)) better = blocker;
                if (better != null) target = better;
            }
            targetRefresh = refresh;
        }

        // 전투 유닛만 본다. 마차·시설까지 넣으면 아군에게 가던 적이 지나치는 마차로 대상을 바꾼다 - 비비기와 무관한 변화다.
        private IDamageable FindBetterInRange(IReadOnlyList<IDamageable> candidates)
        {
            inRangeBuffer.Clear();
            foreach (var candidate in candidates)
            {
                if (candidate is IBattleCombatant { IsAlive: true, IsFleeing: false } && IsInRange(candidate)) inRangeBuffer.Add(candidate);
            }
            var best = tacticsBehaviors != null ? tacticsBehaviors.TargetSelector.Select(Position, inRangeBuffer) : spatialQuery.FindNearest(Position, inRangeBuffer);
            return best != null && IsAtLeastAsGoodAsTarget(best) ? best : null;
        }

        private bool IsInRange(IDamageable other) => (other.Position - Position).sqrMagnitude <= stats.Range * stats.Range;
        // 방향성 지시가 없으면 최근접 기준이라 사거리 안의 적이 언제나 낫다.
        private bool IsAtLeastAsGoodAsTarget(IDamageable candidate) => tacticsBehaviors == null || tacticsBehaviors.TargetSelector.IsAtLeastAsGood(candidate, target);

        // 치유사 교전(기획 156) - 공격 주기·사거리·타격 지연은 공격과 같은 경로(TryAttack)를 쓰고, 대상과 위치만 HealerTactics가 정한다.
        // 다친 아군이 없으면 공격하지 않고 위치만 잡는다(§6-7).
        private void TickEngageAsHealer(float deltaTime, IReadOnlyList<IDamageable> allEnemies, IReadOnlyList<IBattleCombatant> sameSideUnits)
        {
            // 인식 목록은 방진 형성이 아군 전체 것을 모아 읽는다 - 치유사도 계속 갱신한다.
            var recognized = tacticsBehaviors.RecognitionTracker.TickAndGetRecognized(deltaTime, allEnemies, tacticsBehaviors.RadiusZone);

            var healer = tacticsBehaviors.Healer;
            var home = tacticsBehaviors.HomePosition;
            var pursuit = tacticsBehaviors.PursuitPolicy;
            var zone = tacticsBehaviors.RadiusZone;
            if (healer.UpdateTarget(deltaTime, this, sameSideUnits, home, stats.Range, stats.AttackInterval, pursuit, zone))
            {
                TryRollFleeCheck(); // §7.6 체크 이벤트 2 - 타겟 (재)결정 시
            }
            target = healer.Target;

            var isOutsideRadius = !zone.Contains(Position);
            var justHealed = target != null && TryAttack(deltaTime, target);

            // 자기 보호는 회복 대상이 아니라 자신에게 가장 가까운 적을 피한다. 공격 유닛처럼 인식한 적에만 반응한다.
            // 언제 물러날지는 자기 보호 지시가, 어디로 물러날지는 아군 군집이 정한다.
            var nearestEnemy = spatialQuery.FindNearest(Position, recognized);
            var destination = nearestEnemy != null && tacticsBehaviors.SelfPreservationModifier.TryGetOverrideMovement(
                deltaTime, Position, nearestEnemy, stats.Range, out var overrideDestination)
                ? healer.TryGetRetreatDestination(this, sameSideUnits, nearestEnemy, stats.Range, out var retreat) ? retreat : overrideDestination
                : healer.ComputeMoveTarget(this, sameSideUnits, recognized, home, stats.Range, pursuit, zone);
            MoveWithinLimits(destination, deltaTime);

            // 활동 반경·추적 지침은 파티 전체 설정이라 치유사도 따른다 - 이탈 판정이 나면 반경 안의 다른 아군을 먼저 찾고, 없으면 배치 위치로 돌아간다.
            if (target != null && pursuit.ShouldDisengage(deltaTime, isOutsideRadius, justHealed))
            {
                isReturning = !healer.TryRetargetWithinZone(this, sameSideUnits, home, stats.Range, pursuit, zone);
                target = healer.Target;
            }
        }

        // 트리거되면 인식된 적 중 반경 내의 적으로 재타겟하고, 없으면 타겟을 비우고 복귀 상태로
        // 전환한다(Docs/기획/시스템/12번 §2.3).
        private void Disengage(IReadOnlyList<IDamageable> recognized)
        {
            var withinRadius = new List<IDamageable>();
            foreach (var candidate in recognized)
            {
                if (tacticsBehaviors.RadiusZone.Contains(candidate.Position))
                {
                    withinRadius.Add(candidate);
                }
            }

            target = withinRadius.Count > 0 ? tacticsBehaviors.TargetSelector.Select(Position, withinRadius) : null;
            isReturning = target == null;
        }

        // 자기보호가 발동 중이면 포지셔닝을 덮어쓴다 - Kiting과 Stationary처럼 서로 반대되는 값이
        // 같은 유닛에 함께 선택될 수 있어, 이 우선순위로 모순을 해소한다(Docs/설계/12번 §4). 최종
        // 목적지는 HoldPosition 전용 clamp(활동 반경) → 전장 경계 clamp(프리셋 무관, §2.2-1) 순으로
        // 한 번씩 더 거친다.
        private void MoveTowardTacticalDestination(float deltaTime, IDamageable currentTarget, IReadOnlyList<IBattleCombatant> sameSideUnits)
        {
            var desiredDestination = tacticsBehaviors.SelfPreservationModifier.TryGetOverrideMovement(
                deltaTime, Position, currentTarget, stats.Range, out var overrideDestination)
                ? overrideDestination
                : tacticsBehaviors.PositioningStrategy.ComputeMoveTarget(this, Position, currentTarget, stats.Range, tacticsBehaviors.HomePosition, sameSideUnits);
            MoveWithinLimits(desiredDestination, deltaTime);
        }

        private void MoveWithinLimits(Vector2 desiredDestination, float deltaTime)
        {
            var clampedDestination = tacticsBehaviors.PursuitPolicy.ClampDestination(desiredDestination, tacticsBehaviors.RadiusZone);
            // 전장 경계 하드 캡(Docs/기획/시스템/12번 §2.2-1) - 추적 프리셋이 무엇이든 상관없이 항상 적용된다.
            // 카메라가 못 가는 곳은 캐릭터도 스스로 못 간다는 원칙(사기 도주 TickFlee는 별도 경로라 예외).
            clampedDestination = tacticsBehaviors.FieldBoundaryZone.ClampToZone(clampedDestination);
            debugMoveTarget = clampedDestination;
            MoveToward(clampedDestination, deltaTime);
        }

        // 배치 위치로 복귀한다 - 도착하면 Returning을 해제하고 다음 틱부터 통상 Engaging으로
        // 돌아간다(타겟이 없으면 기존 널 타겟 분기가 자연히 재탐색한다).
        private void TickReturning(float deltaTime)
        {
            debugMoveTarget = tacticsBehaviors.HomePosition;
            MoveToward(tacticsBehaviors.HomePosition, deltaTime);
            var distance = (Position - tacticsBehaviors.HomePosition).magnitude;
            if (distance <= ReturnArrivalDistance || crowdState.IsSpotUnreachable || (distance <= OccupiedReturnArrivalDistance && crowd.IsOccupied(this, tacticsBehaviors.HomePosition)))
            {
                isReturning = false;
                crowdState = default;
            }
        }

        // 사거리 안일 때만 공격을 시작하고 쿨다운을 소모한다(간격은 공격 시작 기준, 설계 124 §5.1). 이번 틱에 타격이 들어갔는지
        // (justLandedHit)를 반환해 IPursuitPolicy.ShouldDisengage(OffensiveJudgment)가 참조할 수 있게 한다.
        private bool TryAttack(float deltaTime, IDamageable currentTarget)
        {
            var distance = (currentTarget.Position - Position).magnitude;
            if (distance > stats.Range) return landedHitThisTick;

            if (!IsHealer) attackCooldown -= deltaTime; // 치유사는 Tick에서 줄인다.
            // 앞 타격이 아직 예비 동작 중이면 새 공격을 시작하지 않는다(타격 지연이 간격보다 긴 데이터 오류 대비).
            // 공격 동작이 끝나기 전에는 새 공격을 시작하지 않는다(클립 길이가 간격보다 긴 데이터 오류 대비, 설계 125 §5.1).
            if (attackCooldown > 0f || pendingHitTarget != null || IsAttacking) return landedHitThisTick;

            attackCooldown = stats.AttackInterval;
            attackRemaining = attackDuration;
            OnAttackStarted?.Invoke(currentTarget);
            pendingHitTarget = currentTarget;
            pendingHitRemaining = attackHitDelay;
            if (attackHitDelay <= 0f) ResolvePendingHit();
            return landedHitThisTick;
        }

        // 교전 분기(사거리 밖이면 TryAttack을 부르지 않는 경로 포함)와 무관하게 예비 동작 시간이 흐르도록 Tick 앞부분에서 진행한다.
        // 도주 중에도 진행한다 - 도주 보류 중 타격 프레임에 도달하면 피해를 준다(설계 125 §5.1, 설계 124의 "도주 시 즉시 취소" 대체).
        private void AdvancePendingHit(float deltaTime)
        {
            if (pendingHitTarget == null) return;
            pendingHitRemaining -= deltaTime;
            if (pendingHitRemaining <= 0f) ResolvePendingHit();
        }

        // 타격 시점에 대상이 죽었거나 사거리 밖이면 헛손질 - 쿨다운은 시작 때 이미 소모됐다(기획 122 §8.2).
        private void ResolvePendingHit()
        {
            var hitTarget = pendingHitTarget;
            pendingHitTarget = null;
            if (hitTarget is not { IsAlive: true }) return;
            if ((hitTarget.Position - Position).magnitude > stats.Range) return;

            // 회복이 평타(기획 156) - 사거리가 길어도 화살을 쏘지 않는다.
            if (IsHealer) (hitTarget as IBattleCombatant)?.ReceiveHeal(stats.Attack);
            // 원거리는 피해 대신 화살을 쏜다 - 피해는 도착 때 투사체 시스템이 준다(설계 128 §5.3). OnAttacked·추격용 타격 신호는 발사 시점 그대로.
            else if (IsRanged && projectileLauncher != null) projectileLauncher.Launch(this, hitTarget, stats.Attack);
            else hitTarget.TakeDamage(damageFormula.ComputeDamage(stats.Attack, hitTarget.Defense), this);
            OnAttacked?.Invoke(hitTarget);
            landedHitThisTick = true;
        }

        // 교전·방향성 지시·복귀가 모두 이 한 곳을 지난다 - 장애물 회피를 여기 두면 포지셔닝 전략마다 따로 고치지
        // 않아도 된다(설계 72번 §9-2). 목적지가 장애물 안이면 바깥으로 보정하고(기획 71번 §4-14), 공격 대상은 피하지 않는다.
        private void MoveToward(Vector2 destination, float deltaTime)
        {
            // 공격 동작 중에는 AI 이동(접근·포지셔닝·복귀)을 멈춘다(설계 125 §5.1) - 밀어내기·장애물 빼내기는 ResolveOverlaps라 영향 없음.
            if (IsAttacking)
            {
                debugMoveTarget = null;
                return;
            }
            var corrected = obstacleNavigator.CorrectDestination(Position, destination);
            if (debugMoveTarget.HasValue) debugMoveTarget = corrected;
            if ((corrected - Position).sqrMagnitude <= 0.0001f) return;

            var direction = Steer(corrected, target, deltaTime);
            Position += direction * EffectiveMoveSpeed * obstacleNavigator.GetSpeedMultiplier(Position) * deltaTime;
        }

        // 사기 3단계(기획 §7.2/§7.5, 설계 14번 §4/§9.1) - UnitMorale 자기 자신의 값으로 판정한다.
        // PartyMorale과 완전히 같은 임계치를 공유한다(MoraleTierExtensions).
        private MoraleTier UnitTier => unitMorale.ToMoraleTier();
        private float DefenseMoraleMultiplier => UnitTier == MoraleTier.High ? MoraleTuning.HighTierDefenseMultiplier : 1f;
        private float MoveSpeedMoraleMultiplier => UnitTier == MoraleTier.High ? MoraleTuning.HighTierMoveSpeedMultiplier : 1f;
        // 저사기 "패닉 스노우볼" - 동기화 속도가 가속돼 다음 파동에 더 빠르게 휩쓸린다.
        private float EffectiveSyncRate => stats.MoraleSyncRate * (UnitTier == MoraleTier.Low ? MoraleTuning.LowTierSyncMultiplier : 1f);
        private float EffectiveMoveSpeed => stats.MoveSpeed * MoveSpeedMoraleMultiplier;

        // 이동 뒤 겹침 정리 - 유닛끼리 밀어내기(양 진영, 설계 161 §5.1) 다음에 장애물 빼내기(안전망, 기획 71번 §4-13)를 둬야 밀려서 마차 안에 머무는
        // 일이 없다. 공격 중에도 밀린다.
        private void ResolveOverlaps(float deltaTime)
        {
            Position += crowd.ComputePushVelocity(this, Position) * deltaTime;
            Position = obstacleNavigator.ResolvePenetration(Position);
        }

        // 앞을 막는 유닛을 먼저 비켜 갈 자리를 정하고, 그 자리로 가는 길을 마차·시설 조향이 다시 고친다 - 움직이지 않는 장애물이 마지막에 우선한다.
        private Vector2 Steer(Vector2 destination, IDamageable ignored, float deltaTime)
        {
            var waypoint = crowd.FindWaypoint(this, Position, destination, ignored, deltaTime, ref crowdState);
            return obstacleNavigator.Steer(Position, waypoint, ignored, ref avoidanceState);
        }

        // 괴수 타입 전용 지속 재생(기획 08번 §13.1) - 교전/도주/복귀 상태와 무관하게 항상 적용한다.
        // 나머지 타입은 HpRegenPerSecond가 0이라 조기 반환되어 비용이 없다.
        private void ApplyRegen(float deltaTime)
        {
            if (stats.HpRegenPerSecond <= 0f) return;
            currentHp = Mathf.Min(stats.MaxHp, currentHp + stats.HpRegenPerSecond * deltaTime);
        }

        public void ReceiveHeal(float amount)
        {
            if (!IsAlive || isFleeing || amount <= 0f) return;
            currentHp = Mathf.Min(stats.MaxHp, currentHp + amount);
        }

        // 매초 개인 목표치(파동으로만 갱신, §7.4) 쪽으로 다가간다 - PartyMorale을 더 이상 직접
        // 참조하지 않는다. 기존처럼 "0 이하 = 즉시 도주"가 아니다 - §7.6 확률 체크는 파동 수신/타겟
        // 결정/피격 세 지점에서만 굴린다(TryRollFleeCheck).
        private void TickMorale(float deltaTime)
        {
            unitMorale = Mathf.Clamp(
                Mathf.MoveTowards(unitMorale, personalTargetMorale, EffectiveSyncRate * deltaTime), 0f, 100f);
        }

        // 사기 파동(§7.3)이 자신에게 닿았을 때 MoraleWaveCoordinator가 호출한다(IBattleCombatant 구현).
        public void ReceiveMoraleWave(float delta)
        {
            personalTargetMorale = Mathf.Clamp(personalTargetMorale + delta, 0f, 100f);
            if (delta < 0f) TryRollFleeCheck(); // §7.6 체크 이벤트 1 - 하락 파동만
        }

        // 이 유닛이 상대를 처치했을 때 피해자의 TakeDamage가 호출한다(IBattleCombatant 구현) - 자기
        // 자신의 partyMorale/waveCoordinator를 이미 들고 있어 상대 진영 참조 없이 해결된다.
        public void NotifyKilledEnemy()
        {
            var delta = partyMorale.NotifyEnemyKilled();
            waveCoordinator.SpawnWave(Position, delta); // §7.3 중심 좌표 = 처치한(공격자) 캐릭터 위치
        }

        // §7.6 체크 이벤트 3곳(파동 수신/타겟 결정/피격)에서 공통으로 호출한다. 고정 주기 체크가 아니라
        // 이 세 이벤트에만 붙어 있어야 한다(사용자 확정) - 새 호출부를 추가할 때도 이 원칙을 지킬 것.
        private void TryRollFleeCheck()
        {
            if (isFleeing || unitMorale > MoraleTuning.FleeCandidateThreshold) return;

            var x = (MoraleTuning.FleeCandidateThreshold - unitMorale) / MoraleTuning.FleeCandidateThreshold;
            var probability = MoraleTuning.FleeProbabilityFloor
                + (100f - MoraleTuning.FleeProbabilityFloor) * Mathf.Pow(x, MoraleTuning.FleeProbabilityExponent);

            if (UnityEngine.Random.value * 100f >= probability) return;

            DecideFlee();
        }

        // 도주 결정 본체 - 확률 판정과 분리해 테스트가 직접 부를 수 있게 했다(설계 125 §6.1). 공격 동작 중이면 도주 이동을 보류한다(§5.1).
        internal void DecideFlee()
        {
            if (isFleeing) return;
            isFleeing = true;
            fleeDirection = ComputeFleeDirection(currentTargets);
            fleeDecisionPosition = Position; // 이 순간 위치가 파동 중심(§7.6) - 도주 완료 시점이 아니다.
            fleeHeld = IsAttacking;
            fleeHoldRemaining = FleeMotionCancelDelay;
        }

        // 도주 보류(설계 125 §5.1): 제자리에서 공격 동작을 잇는다. 공격이 끝나면 해제(타격이 났거나 딜레이 전에 끝난 경우),
        // 딜레이가 끝났는데 아직 타격 전이면 공격을 취소하고 해제한다. 타격이 이미 났으면 딜레이가 지나도 공격 끝까지 기다린다.
        private void TickFleeHold(float deltaTime)
        {
            fleeHoldRemaining -= deltaTime;
            if (!IsAttacking)
            {
                fleeHeld = false;
                return;
            }
            if (fleeHoldRemaining <= 0f && pendingHitTarget != null)
            {
                pendingHitTarget = null;
                attackRemaining = 0f;
                fleeHeld = false;
                OnAttackCanceled?.Invoke();
            }
        }

        // "필드 중심(원점)→자기 위치" 방향과 "가장 가까운 적→자기 위치" 방향을 더해 도주 방향을 정한다.
        // 원점 기준 방향만 쓰면, 정작 자신을 위협하는 적이 옆이나 앞쪽에 있어도 그걸 등지지 않고
        // 엉뚱한 방향으로 도망칠 수 있다 - 두 방향을 합치면 "전장 밖으로" + "위협을 등지고"가 함께
        // 반영된다. 두 방향이 서로 상쇄되거나(반대로 정확히 겹침) 애초에 계산할 수 없는(원점 위치+
        // 주변에 적 없음) 예외적 경우만 무작위 방향으로 대체한다(UnitCrowd의 겹침 처리와 동일한 패턴).
        private Vector2 ComputeFleeDirection(IReadOnlyList<IDamageable> targets)
        {
            var awayFromCenter = Position.sqrMagnitude > 0.0001f ? Position.normalized : Vector2.zero;

            var nearestEnemy = spatialQuery.FindNearest(Position, targets);
            var awayFromNearestEnemy = Vector2.zero;
            if (nearestEnemy != null)
            {
                var toSelf = Position - nearestEnemy.Position;
                awayFromNearestEnemy = toSelf.sqrMagnitude > 0.0001f ? toSelf.normalized : Vector2.zero;
            }

            var combined = awayFromCenter + awayFromNearestEnemy;
            return combined.sqrMagnitude > 0.0001f ? combined.normalized : UnityEngine.Random.insideUnitCircle.normalized;
        }

        // fleeDirection으로 이동만 한다 - 타겟팅/공격 없음(기획 §7.3 "이동/공격을 멈추고").
        private void TickFlee(float deltaTime)
        {
            // 붙은 마차·시설 사이를 지나는 중이면 도주도 느려진다(설계 72번 §12) - 도주 완료 판정은 실제 이동량 기준이라 그만큼 늦어진다.
            var step = EffectiveMoveSpeed * obstacleNavigator.GetSpeedMultiplier(Position) * deltaTime;
            // 도주도 마차·시설을 피한다(기획 71번 §4-11). 목적지가 없어 도주 방향 앞의 가상 목적지로 조향만 받는다 -
            // 이동 거리 누적(도주 완료 판정)은 실제 이동량 그대로다. 뷰 연출용 FleeVelocity는 원래 방향 유지.
            var probe = Position + fleeDirection * ObstacleAvoidanceTuning.FleeProbeDistance;
            var direction = Steer(probe, null, deltaTime);
            Position += direction * step;
            fledDistance += step;

            if (fledDistance >= fleeTravelDistance)
            {
                hasLeftBattle = true;
                var delta = partyMorale.NotifyFled(); // §7.2 - 도주도 "전투 불능"에 포함된다
                waveCoordinator.SpawnWave(fleeDecisionPosition, delta); // 완료 시점이 아니라 결정 시점 위치(§7.6)
                OnFled?.Invoke();
            }
        }

        public void TakeDamage(float amount, IBattleCombatant attacker)
        {
            if (!IsAlive) return;
            currentHp = Mathf.Max(canDie ? 0f : UndyingMinHp, currentHp - amount);
            OnDamaged?.Invoke(amount);
            // 재탐색 트리거(기획 08번 §5.1-1) - 타겟이 사거리 밖(접근 중)인 상태에서 피격당하면 다음
            // Tick에서 재탐색한다. 이미 사거리 안에서 교전 중이면 이 거리 비교 자체가 성립하지 않아
            // 별도 분기 없이 자동으로 무시된다.
            if (target is { IsAlive: true } && (target.Position - Position).magnitude > stats.Range)
            {
                retargetRequested = true;
            }
            // 피격 인식("근접 또는 피격", 기획 §2.1) - 공격자는 항상 즉시 인식된다. 인식 유형이
            // 시간/거리 기반이라도, 이미 나를 공격한 상대를 모른 척할 이유가 없어 유형과 무관하게
            // 적용한다(EnemyRecognitionTrackerBase.NotifyAttackedBy가 그 개체만 recognized에 추가).
            tacticsBehaviors?.RecognitionTracker.NotifyAttackedBy(attacker);
            // 자기보호(FallBackOnHeavyDamage/RetreatOnHit)가 피격 시점을 알아야 한다 - MaxHp가 0
            // 이하일 일은 없으니(스탯 검증은 범위 밖) 나눗셈 가드는 생략.
            tacticsBehaviors?.SelfPreservationModifier.NotifyDamaged(amount, currentHp / MaxHp);
            if (currentHp <= 0f)
            {
                var delta = partyMorale.NotifyDeath();
                waveCoordinator.SpawnWave(Position, delta); // §7.3 중심 좌표 = 사망한 캐릭터 위치
                attacker.NotifyKilledEnemy(); // §7.1 처치 회복(+4) - 공격자 진영에 반영
                OnDied?.Invoke();
            }
            else if (!canDie && currentHp <= UndyingMinHp)
            {
                DecideFlee(); // 강제 도주(기획 156 §3.4) - 도주 중에도 표적으로 남지만 HP는 1에서 더 줄지 않는다.
            }
            else
            {
                TryRollFleeCheck(); // §7.6 체크 이벤트 3 - 피격 시
            }
        }

    }
}
