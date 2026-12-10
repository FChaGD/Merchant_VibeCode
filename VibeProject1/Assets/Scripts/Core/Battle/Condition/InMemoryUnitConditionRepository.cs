using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// IUnitConditionRepository의 인메모리 구현(설계 15번, 147) - InMemoryFormationRepository와 같은 성격(Bootstrap 상주, 앱 재시작 시 소멸).
    /// 명단에서 빠진 캐릭터의 기록은 고용 명단 변경 신호를 받아 여기서 지운다 - 사망 제거·이벤트 이탈·새 게임이 모두 이 한 경로로 정리되므로
    /// 호출처마다 정리 호출을 두지 않는다(설계 147 §4.2). 상단 전체 변경 신호가 아닌 이유: 마차·시설 변경에는 정리할 기록이 없다.
    /// 재합류하면 기록이 없어 최대 HP로 시작한다. 스탯 테이블(최대 HP·자기 회복 능력)은 여기서만 들어 유닛 Id → 캐릭터 행 조회를 한 곳에 둔다.
    /// </summary>
    public class InMemoryUnitConditionRepository : MonoBehaviour, IUnitConditionRepository, IManagedComponent
    {
        private readonly Dictionary<string, float> currentHpById = new();
        private readonly Dictionary<string, float> recoveryCapById = new();
        private readonly HashSet<string> deadUnitIds = new();
        private readonly List<string> trackedIds = new();
        private readonly List<string> staleIds = new();
        private readonly HashSet<string> presentIds = new();
        private readonly HashSet<string> warnedMissingRate = new();

        // 엑셀 임포트 결과 테이블(Docs/설계/17번 §6) - roleGroupMap과 같은 배선 전례.
        [SerializeField] private CharacterStatsTableAsset characterStatsTable;

        private ICaravanRosterProvider rosterProvider;
        private IHiredCharacterRoster hiredRoster;

        public event Action<string, float, float> BattleResultApplied;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IUnitConditionRepository>(this);
            registrar.Register<IUnitConditionReader>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            registrar.TryResolve(out ICaravanRosterProvider roster);
            registrar.TryResolve(out IHiredCharacterRoster hired);
            Initialize(characterStatsTable, roster, hired);
        }

        /// <summary>DI 없이 의존성을 넣는다(테스트용 겸 ResolveDependencies 공용 경로). roster = 유닛 목록 조회, hired = 명단 정리 신호.</summary>
        public void Initialize(CharacterStatsTableAsset statsTable, ICaravanRosterProvider roster, IHiredCharacterRoster hired)
        {
            characterStatsTable = statsTable;
            rosterProvider = roster;
            if (hiredRoster != null) hiredRoster.OnHiredChanged -= HandleRosterChanged;
            hiredRoster = hired;
            if (hiredRoster != null) hiredRoster.OnHiredChanged += HandleRosterChanged;
        }

        private void OnDestroy()
        {
            if (hiredRoster != null) hiredRoster.OnHiredChanged -= HandleRosterChanged;
        }

        public bool TryGetCurrentHp(string unitId, out float currentHp) => currentHpById.TryGetValue(unitId, out currentHp);

        public bool IsDead(string unitId) => deadUnitIds.Contains(unitId);

        public void ApplyBattleResult(string unitId, float currentHp, bool died)
        {
            if (died)
            {
                deadUnitIds.Add(unitId);
                currentHpById.Remove(unitId);
                recoveryCapById.Remove(unitId);
                return;
            }

            var before = GetCurrentHpOrMax(unitId);
            currentHpById[unitId] = currentHp;
            BattleResultApplied?.Invoke(unitId, before, currentHp);
        }

        public void SetCurrentHp(string unitId, float currentHp)
        {
            var max = GetMaxHp(unitId);
            currentHpById[unitId] = max > 0f ? Mathf.Clamp(currentHp, 0f, max) : Mathf.Max(0f, currentHp);
        }

        public bool TryGetRecoveryCap(string unitId, out float cap) => recoveryCapById.TryGetValue(unitId, out cap);

        public void SetRecoveryCap(string unitId, float cap) => recoveryCapById[unitId] = cap;

        public void ClearRecoveryCap(string unitId) => recoveryCapById.Remove(unitId);

        public IReadOnlyList<string> TrackedUnitIds
        {
            get
            {
                trackedIds.Clear();
                if (rosterProvider == null) return trackedIds;
                foreach (var unit in rosterProvider.GetRoster())
                {
                    // 캐릭터(용병)만 HP 추적 대상 - 마차/시설은 내구도로 따로 다룬다(기획 13번 §2).
                    if (unit is IMercenaryUnit && !deadUnitIds.Contains(unit.Id)) trackedIds.Add(unit.Id);
                }
                return trackedIds;
            }
        }

        public float GetMaxHp(string unitId)
        {
            var mercenary = FindMercenary(unitId);
            if (mercenary == null || characterStatsTable == null || !characterStatsTable.TryGetEntry(mercenary.CharacterId, out var entry)) return 0f;
            return entry.MaxHp;
        }

        public float GetSelfRecoveryRate(string unitId)
        {
            var mercenary = FindMercenary(unitId);
            if (mercenary != null && characterStatsTable != null && characterStatsTable.TryGetEntry(mercenary.CharacterId, out var entry)) return entry.SelfRecoveryRate;
            if (warnedMissingRate.Add(unitId)) Debug.LogWarning($"{nameof(InMemoryUnitConditionRepository)}: 유닛 '{unitId}'의 자기 회복 능력이 없어 0으로 본다(Tools/Game/Table/Import Character Stats).");
            return 0f;
        }

        public float GetCurrentHpOrMax(string unitId) => currentHpById.TryGetValue(unitId, out var hp) ? hp : GetMaxHp(unitId);

        private IMercenaryUnit FindMercenary(string unitId)
        {
            if (rosterProvider == null) return null;
            foreach (var unit in rosterProvider.GetRoster())
            {
                if (unit.Id == unitId && unit is IMercenaryUnit mercenary) return mercenary;
            }
            return null;
        }

        private void HandleRosterChanged()
        {
            if (rosterProvider == null) return;
            var present = presentIds;
            present.Clear();
            foreach (var unit in rosterProvider.GetRoster()) present.Add(unit.Id);

            staleIds.Clear();
            foreach (var id in currentHpById.Keys) if (!present.Contains(id)) staleIds.Add(id);
            foreach (var id in recoveryCapById.Keys) if (!present.Contains(id)) staleIds.Add(id);
            foreach (var id in deadUnitIds) if (!present.Contains(id)) staleIds.Add(id);
            foreach (var id in staleIds)
            {
                currentHpById.Remove(id);
                recoveryCapById.Remove(id);
                deadUnitIds.Remove(id);
            }
        }
    }
}
