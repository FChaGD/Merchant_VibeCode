using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투를 화면 프레임과 무관하게 일정한 간격으로 진행시킨다(설계 162) - 계산 간격이 달라지면 승패까지 달라져 주사율·프레임 저하가 결과를 바꾼다.
    /// FixedUpdate는 간격이 프로젝트 전체 설정이고 화면 없이 도는 실행기·테스트가 쓸 수 없어 따로 둔다. 전투마다 루프가 하나씩 새로 만든다.
    /// </summary>
    public sealed class BattleTickClock : IBattleTickReader
    {
        // 바꾸면 전투 결과가 달라진다 - 설계 162 §3의 비교를 다시 잴 것.
        public const float TickSeconds = 1f / 60f;
        // 넘는 시간은 버린다 - 계산이 밀려 다음 프레임의 틱이 계속 늘어나는 것을 막는다. 고배속에서는 전투가 배속보다 느려진다(설계 162 §6.1).
        public const int MaxTicksPerFrame = 20;
        // 1배속의 상한 - 15fps까지는 전투가 실제 속도로 흐르고, 그보다 느리면 화면이 더 끊기는 대신 전투가 느려진다(설계 172 §5).
        public const int NormalTicksPerFrame = 4;

        private float accumulated;

        public int TickCount { get; private set; }
        /// <summary>한 프레임에 돌릴 틱의 상한. 배속만큼 늘린다 - 디버그 배속에서 전투만 느려지지 않게.</summary>
        public static int LimitFor(float timeScale) =>
            BattleOptimization.TickLimit ? Mathf.Clamp(Mathf.CeilToInt(NormalTicksPerFrame * timeScale), NormalTicksPerFrame, MaxTicksPerFrame) : MaxTicksPerFrame;

        public float Alpha => Mathf.Clamp01(accumulated / TickSeconds);

        /// <summary>프레임 경과 시간만큼 틱을 돌린다. tick이 false를 돌려주면(전투 정지·교체) 이번 프레임의 남은 틱을 돌리지 않는다.</summary>
        public void Run(float elapsed, Func<bool> tick, int maxTicks = MaxTicksPerFrame)
        {
            accumulated = Mathf.Min(accumulated + elapsed, maxTicks * TickSeconds);
            while (accumulated >= TickSeconds)
            {
                accumulated -= TickSeconds;
                TickCount++;
                if (!tick()) return;
            }
        }
    }
}
