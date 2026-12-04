using System;

namespace Game.Core
{
    /// <summary>메뉴가 열려 있는 동안 게임을 멈추고 게임 입력을 끈다(설계 143 §5.1·§5.2). 닫으면 열기 전 배속으로 되돌린다(디버그 배속 유지).</summary>
    public sealed class MenuPauseController : IDisposable
    {
        private readonly IMenuOpenSignal signal;
        private readonly IInputSuspender input;
        private readonly Func<float> getTimeScale;
        private readonly Action<float> setTimeScale;
        private float? scaleBeforeOpen;

        public MenuPauseController(IMenuOpenSignal signal, IInputSuspender input, Func<float> getTimeScale, Action<float> setTimeScale)
        {
            this.signal = signal;
            this.input = input;
            this.getTimeScale = getTimeScale;
            this.setTimeScale = setTimeScale;
            signal.MenuOpenChanged += Apply;
        }

        private void Apply(bool open)
        {
            if (open == scaleBeforeOpen.HasValue) return;
            if (open)
            {
                scaleBeforeOpen = getTimeScale();
                setTimeScale(0f);
            }
            else
            {
                setTimeScale(scaleBeforeOpen.Value);
                scaleBeforeOpen = null;
            }
            input?.SetSuspended(open);
        }

        public void Dispose()
        {
            signal.MenuOpenChanged -= Apply;
            Apply(false);
        }
    }
}
