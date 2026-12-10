using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 캐릭터 HP 회복 매니저(설계 147 §5, 기획 146). 회복 계기(전투 결과·5초 회복 신호·상행 종료·숙소 하루)를 한 곳에서 받아 HpRecoveryRules로
    /// 계산하고 HP 저장소에 기록한다. 회복을 장소별 코드(상행·숙소)에 흩지 않고 여기에 모은 이유: 주점·지원가 회복이 더해질 때 진입점만 늘리면
    /// 되게 하기 위해서다(설계 147 §3 B안). 저장소는 보관만 한다.
    /// 판정 시계·상행 계기는 FieldManager 하위지만 전역 DI 등록이라 Bootstrap 상주인 이 매니저가 바로 구독한다(둘 다 영속).
    /// </summary>
    public class CharacterRecoveryManager : MonoBehaviour, IRestDayRecovery, IManagedComponent
    {
        [Tooltip("5초 회복 신호마다 자가 회복량(기획 146 §3.3).")]
        [SerializeField] private float tripRecoveryAmount = 5f;
        [Tooltip("숙소 휴식 하루 회복 비율 - 최대 HP 대비(기획 146 §3.2).")]
        [SerializeField] private float innRecoveryRatio = 0.3f;

        private readonly List<string> targets = new();
        private IUnitConditionRepository repository;
        private ITripCheckSignal checks;
        private ITripMilestoneSource milestones;

        public void RegisterSelf(IDependencyRegistrar registrar) => registrar.Register<IRestDayRecovery>(this);

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            registrar.TryResolve(out IUnitConditionRepository resolvedRepository);
            registrar.TryResolve(out ITripCheckSignal resolvedChecks);
            registrar.TryResolve(out ITripMilestoneSource resolvedMilestones);
            if (resolvedRepository == null) Debug.LogWarning($"{nameof(CharacterRecoveryManager)}: {nameof(IUnitConditionRepository)}가 없어 HP 회복을 하지 않는다(Tools > Game > Build Bootstrap Scene).");
            if (resolvedChecks == null || resolvedMilestones == null) Debug.LogWarning($"{nameof(CharacterRecoveryManager)}: 판정 시계·상행 계기가 없어 자가 회복을 하지 않는다(Tools > Game > Build Bootstrap Scene).");
            Initialize(resolvedRepository, resolvedChecks, resolvedMilestones);
        }

        /// <summary>DI 없이 의존성을 넣는다(테스트용 겸 ResolveDependencies 공용 경로). 자기 회복 능력은 저장소가 스탯 테이블에서 읽는다.</summary>
        public void Initialize(IUnitConditionRepository repo, ITripCheckSignal checkSignal, ITripMilestoneSource milestoneSource)
        {
            Unbind();
            repository = repo;
            checks = checkSignal;
            milestones = milestoneSource;
            if (repository != null) repository.BattleResultApplied += HandleBattleResult;
            if (checks != null) checks.RecoveryCheck += HandleRecoveryCheck;
            if (milestones != null) milestones.Raised += HandleMilestone;
        }

        public void RecoverOneDay()
        {
            if (repository == null) return;
            foreach (var id in Snapshot())
            {
                var max = repository.GetMaxHp(id);
                if (max <= 0f) continue;
                repository.SetCurrentHp(id, HpRecoveryRules.InnRecovered(repository.GetCurrentHpOrMax(id), max, innRecoveryRatio));
            }
        }

        private void HandleBattleResult(string unitId, float hpBefore, float hpAfter)
        {
            // 피해가 없으면 이전 상한을 그대로 둔다 - 회복 중이던 몫을 이어 간다(기획 146 §3.3, 2026-12-10).
            if (HpRecoveryRules.TryComputeCap(hpBefore, hpAfter, repository.GetSelfRecoveryRate(unitId), out var cap)) repository.SetRecoveryCap(unitId, cap);
        }

        private void HandleRecoveryCheck()
        {
            if (repository == null) return;
            foreach (var id in Snapshot())
            {
                if (!repository.TryGetRecoveryCap(id, out var cap)) continue;
                var current = repository.GetCurrentHpOrMax(id);
                var next = HpRecoveryRules.Step(current, cap, tripRecoveryAmount);
                if (next > current) repository.SetCurrentHp(id, next);
                if (next >= cap) repository.ClearRecoveryCap(id);
            }
        }

        // 최종 도착·궤주 귀환 모두 상행 종료 신호로 온다 - 마을 진입 시 상한까지 즉시 회복(기획 146 §3.3). 중간 도시는 다른 신호라 해당 없음.
        private void HandleMilestone(TripMilestone milestone)
        {
            if (milestone != TripMilestone.TripEnded || repository == null) return;
            foreach (var id in Snapshot())
            {
                if (!repository.TryGetRecoveryCap(id, out var cap)) continue;
                if (repository.GetCurrentHpOrMax(id) < cap) repository.SetCurrentHp(id, cap);
                repository.ClearRecoveryCap(id);
            }
        }

        // 기록 중 로스터 변경 신호가 와도 순회가 깨지지 않게 복사한다.
        private List<string> Snapshot()
        {
            targets.Clear();
            targets.AddRange(repository.TrackedUnitIds);
            return targets;
        }

        private void Unbind()
        {
            if (repository != null) repository.BattleResultApplied -= HandleBattleResult;
            if (checks != null) checks.RecoveryCheck -= HandleRecoveryCheck;
            if (milestones != null) milestones.Raised -= HandleMilestone;
        }

        private void OnDestroy() => Unbind();
    }
}
