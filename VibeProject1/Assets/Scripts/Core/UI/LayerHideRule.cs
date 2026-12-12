using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>레이어를 숨길지 정하는 참/거짓 신호. 값이 바뀌면 Changed를 낸다.</summary>
    public interface IUIHideCondition
    {
        bool IsActive { get; }
        event Action Changed;
    }

    /// <summary>
    /// 숨김(안 보이고 못 누름) / 입력 차단(보이지만 못 누름, Docs/Refactor/2026-10-26_씬전용.md E-2 - 휴식 진행 중 재화 HUD).
    /// 같은 레이어에 둘이 함께 걸리면 숨김이 우선이다.
    /// </summary>
    public enum LayerHideMode
    {
        Hide,
        BlockInput,
        /// <summary>
        /// 입력 차단 + 버튼 모습 유지(설계 149 §3.4). BlockInput은 버튼을 비활성 색으로 바꿔, 화면이 어두워지는 동안 버튼이 먼저 흐려진다.
        /// </summary>
        BlockInputKeepLook,
    }

    /// <summary>조건이 참인 동안 숨기거나 입력을 막을 레이어 목록(Docs/Refactor/2026-10-26_공통.md B-4). 씬 배선이 규칙표로 등록한다.</summary>
    public readonly struct LayerHideRule
    {
        public IUIHideCondition Condition { get; }
        public IReadOnlyList<CanvasGroup> Layers { get; }
        public LayerHideMode Mode { get; }

        public LayerHideRule(IUIHideCondition condition, IReadOnlyList<CanvasGroup> layers, LayerHideMode mode = LayerHideMode.Hide)
        {
            Condition = condition;
            Layers = layers;
            Mode = mode;
        }
    }

    /// <summary>값을 직접 켜고 끄는 조건 - 패널이 자기 상태(예: 휴식 진행 중)를 규칙 조건으로 내보낼 때 쓴다. 값이 실제로 바뀔 때만 Changed를 낸다.</summary>
    public sealed class UIHideToggle : IUIHideCondition
    {
        public bool IsActive { get; private set; }
        public event Action Changed;

        public void Set(bool active)
        {
            if (IsActive == active) return;
            IsActive = active;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// 기존 신호를 숨김 조건으로 바꾸는 어댑터. 게이트는 신호의 출처(UI 두 축·Field 이벤트 가림)를 모르고 조건만 본다 - Hub와 Field가
    /// 같은 장치를 쓰게 하려는 것이다(S-2).
    /// </summary>
    public static class UIHideConditions
    {
        public static IUIHideCondition ModalPopupOpen(IUIVisibilitySignal signal) => new SignalCondition(() => signal.IsModalPopupOpen, h => signal.ModalPopupOpenChanged += h, h => signal.ModalPopupOpenChanged -= h);

        public static IUIHideCondition ScreenOpen(IUIVisibilitySignal signal) => new SignalCondition(() => signal.IsScreenOpen, h => signal.ScreenOpenChanged += h, h => signal.ScreenOpenChanged -= h);

        public static IUIHideCondition From(IFieldUIHideReader reader) => new ReaderCondition(reader);

        /// <summary>키가 잠겨 있으면 숨김(설계 137 §6.5).</summary>
        public static IUIHideCondition Locked(IUnlockReader reader, string key) => new UnlockCondition(reader, () => !reader.IsUnlocked(key));

        /// <summary>키가 전부 잠겨 있으면 숨김 - 패널은 소속 키 중 하나라도 열리면 보인다(설계 137 §4.2).</summary>
        public static IUIHideCondition AllLocked(IUnlockReader reader, IReadOnlyList<string> keys) => new UnlockCondition(reader, () =>
        {
            foreach (var key in keys)
            {
                if (reader.IsUnlocked(key)) return false;
            }
            return true;
        });

        /// <summary>조건이 전부 참일 때만 숨김(AND) - 해금 잠김에 다른 조건을 더할 때(설계 138 §4.4 출발 버튼).</summary>
        public static IUIHideCondition All(params IUIHideCondition[] conditions) => new AllCondition(conditions);

        /// <summary>대기 중인 시나리오 이동이 없으면 참(설계 138 §4.4).</summary>
        public static IUIHideCondition NoScenarioMovePending(IScenarioMovePending pending) => new PendingCondition(pending);

        private sealed class AllCondition : IUIHideCondition
        {
            private readonly IUIHideCondition[] conditions;
            public AllCondition(IUIHideCondition[] conditions) => this.conditions = conditions;

            public bool IsActive
            {
                get
                {
                    foreach (var condition in conditions)
                    {
                        if (!condition.IsActive) return false;
                    }
                    return true;
                }
            }

            public event Action Changed
            {
                add { foreach (var condition in conditions) condition.Changed += value; }
                remove { foreach (var condition in conditions) condition.Changed -= value; }
            }
        }

        private sealed class PendingCondition : IUIHideCondition
        {
            private readonly IScenarioMovePending pending;
            public PendingCondition(IScenarioMovePending pending) => this.pending = pending;
            public bool IsActive => !pending.HasPending;
            public event Action Changed
            {
                add => pending.Changed += value;
                remove => pending.Changed -= value;
            }
        }

        // 신호 구독은 조건의 Changed 구독자가 있을 때만 건다 - 게이트가 규칙을 교체하면 구독이 함께 풀린다.
        private sealed class SignalCondition : IUIHideCondition
        {
            private readonly Func<bool> read;
            private readonly Action<Action<bool>> subscribe;
            private readonly Action<Action<bool>> unsubscribe;
            private Action changed;

            public SignalCondition(Func<bool> read, Action<Action<bool>> subscribe, Action<Action<bool>> unsubscribe)
            {
                this.read = read;
                this.subscribe = subscribe;
                this.unsubscribe = unsubscribe;
            }

            public bool IsActive => read();

            public event Action Changed
            {
                add { if (changed == null) subscribe(Relay); changed += value; }
                remove { changed -= value; if (changed == null) unsubscribe(Relay); }
            }

            private void Relay(bool _) => changed?.Invoke();
        }

        // 해금 알림 구독도 조건 구독자가 있을 때만 건다 - 게이트가 씬마다 규칙을 갈아 끼워도 해금 관리자(Bootstrap 상주)에 구독이 쌓이지 않는다.
        private sealed class UnlockCondition : IUIHideCondition
        {
            private readonly IUnlockReader reader;
            private readonly Func<bool> read;

            public UnlockCondition(IUnlockReader reader, Func<bool> read)
            {
                this.reader = reader;
                this.read = read;
            }

            public bool IsActive => read();

            public event Action Changed
            {
                add => reader.Changed += value;
                remove => reader.Changed -= value;
            }
        }

        private sealed class ReaderCondition : IUIHideCondition
        {
            private readonly IFieldUIHideReader reader;

            public ReaderCondition(IFieldUIHideReader reader) => this.reader = reader;

            public bool IsActive => reader.IsHidden;

            public event Action Changed
            {
                add => reader.Changed += value;
                remove => reader.Changed -= value;
            }
        }
    }
}
