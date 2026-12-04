using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 해금 재판정(설계 137 §6.4). 조건에 쓰이는 값이 바뀔 때마다 전체 행을 다시 본다(수십 행이라 비용 무시).
    /// 알림 처리 중 다시 불리면(해금에 반응한 대본이 플래그를 세움) 지금 회차가 끝난 뒤 한 번 더 돈다 - 재귀로 들어가면 알림 순서가 뒤엉킨다.
    /// 새로 열리는 키가 없으면 멈추므로 끝없이 돌지 않는다(해금은 일방향, 키 수 유한).
    /// </summary>
    public sealed class UnlockRecalculator
    {
        private readonly UnlockState state;
        private readonly Func<IReadOnlyList<UnlockRow>> rows;
        private readonly Func<EncounterConditionContext> context;
        private readonly EncounterConditionRegistry registry;
        private bool running;
        private bool pending;

        public event Action Changed;
        public event Action<string> Unlocked;

        public UnlockRecalculator(UnlockState state, Func<IReadOnlyList<UnlockRow>> rows, Func<EncounterConditionContext> context, EncounterConditionRegistry registry)
        {
            this.state = state;
            this.rows = rows;
            this.context = context;
            this.registry = registry;
        }

        public void Recalculate()
        {
            if (state.Mode != UnlockMode.Conditional) return;
            if (running)
            {
                pending = true;
                return;
            }

            running = true;
            try
            {
                do
                {
                    pending = false;
                    var opened = new List<string>();
                    foreach (var key in UnlockEvaluator.NewlySatisfied(rows(), state, registry, context()))
                    {
                        if (state.TryUnlock(key)) opened.Add(key);
                    }
                    if (opened.Count == 0) continue;
                    foreach (var key in opened) Unlocked?.Invoke(key);
                    Changed?.Invoke();
                }
                while (pending);
            }
            finally
            {
                running = false;
            }
        }
    }
}
