using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 기능 해금의 Bootstrap 상주 껍데기(설계 137 §6.2). 판정은 UnlockRecalculator, 상태는 UnlockState가 맡고 여기서는 알림 구독과 계약 노출만 한다.
    /// 읽기·조작 계약을 각 타입으로 등록한다 - 상위 타입 등록으로는 조회되지 않는다. 의존성은 전부 선택적이다(없으면 그 계기로 재판정하지 않을 뿐).
    /// </summary>
    public class UnlockManager : MonoBehaviour, IUnlockReader, IUnlockControl, IUnlockHighlightReader, IManagedComponent
    {
        [SerializeField] private UnlockTableAsset table;

        private static readonly IReadOnlyList<UnlockRow> NoRows = Array.Empty<UnlockRow>();

        private readonly UnlockState state = new();
        private UnlockRecalculator recalculator;
        private IEncounterHistoryReader history;
        private IEncounterHistoryChangeSignal historySignal;
        private IDateReader dateReader;
        private bool warnedMissingTable;

        public event Action Changed;
        public event Action<string> Unlocked;

        public UnlockMode Mode => state.Mode;

        /// <summary>디버그 도구 표시용(이름·조건 문자열).</summary>
        public IReadOnlyList<UnlockRow> Rows => table != null ? table.Rows : NoRows;

        private void Awake()
        {
            recalculator = new UnlockRecalculator(state, ReadRows, BuildContext, EncounterConditionRegistry.CreateDefault());
            recalculator.Changed += RaiseChanged;
            recalculator.Unlocked += RaiseUnlocked;
            if (table != null) table.Replaced += recalculator.Recalculate;
        }

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IUnlockReader>(this);
            registrar.Register<IUnlockControl>(this);
            registrar.Register<IUnlockHighlightReader>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            Unsubscribe();
            registrar.TryResolve(out history);
            if (registrar.TryResolve(out historySignal)) historySignal.Changed += Recalculate;
            if (registrar.TryResolve(out dateReader)) dateReader.Changed += Recalculate;
        }

        public bool IsUnlocked(string key) => state.IsUnlocked(key);

        public bool IsHighlighted(string key)
        {
            foreach (var row in Rows) if (row.Key == key) return row.Highlight;
            return false;
        }

        public void SetMode(UnlockMode mode)
        {
            state.SetMode(mode);
            RaiseChanged();
            Recalculate();
        }

        public void ResetToConditions()
        {
            state.ClearForConditions();
            RaiseChanged();
            Recalculate();
        }

        public void ForceUnlock(string key)
        {
            var wasUnlocked = state.IsUnlocked(key);
            state.ForceUnlock(key);
            if (!wasUnlocked) RaiseUnlocked(key);
            RaiseChanged();
        }

        public void ForceLock(string key)
        {
            state.ForceLock(key);
            RaiseChanged();
        }

        private void Recalculate() => recalculator?.Recalculate();

        private IReadOnlyList<UnlockRow> ReadRows()
        {
            if (table != null) return table.Rows;
            if (!warnedMissingTable)
            {
                warnedMissingTable = true;
                Debug.LogWarning($"{nameof(UnlockManager)}: 해금 테이블이 연결되지 않아 조건 모드에서 전부 잠긴다(Tools > Game > Table > Import Unlock → Build Bootstrap Scene).");
            }
            return NoRows;
        }

        private EncounterConditionContext BuildContext() =>
            EncounterConditionContextFactory.CreateGlobal(dateReader != null ? dateReader.Today : default, history);

        private void RaiseChanged() => Changed?.Invoke();
        private void RaiseUnlocked(string key) => Unlocked?.Invoke(key);

        private void Unsubscribe()
        {
            if (historySignal != null) historySignal.Changed -= Recalculate;
            if (dateReader != null) dateReader.Changed -= Recalculate;
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (table != null && recalculator != null) table.Replaced -= recalculator.Recalculate;
        }
    }
}
