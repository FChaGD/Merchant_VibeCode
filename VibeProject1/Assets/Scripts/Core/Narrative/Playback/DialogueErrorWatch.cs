using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 대본이 오류로 멈췄는지 감시한다(설계 149 §3.6, 177 §4) - 마을 이벤트와 정탐이 함께 쓴다.
    /// Yarn은 명령을 찾지 못하거나 명령이 예외를 내면 끝 알림 없이 그 자리에 서고 오류는 로그로만 남긴다. 그래서 "오류가 있었고, 플레이어를 기다리는 것도 아닌데, 한동안 진행이 없다"를 멈춘 것으로 본다.
    /// </summary>
    public sealed class DialogueErrorWatch
    {
        // 연출 명령(최대 4초)보다 길게.
        private const float StallSeconds = 6f;

        private string firstError;   // 뒤따르는 오류는 대개 여파다
        private float stalledSeconds;

        /// <summary>대본 쪽 오류 로그인지 - 무관한 오류는 원인을 흐리므로 예외와 Yarn 오류만 받는다.</summary>
        public static bool IsScriptError(string stackTrace, LogType type)
            => type == LogType.Exception || (type == LogType.Error && stackTrace != null && stackTrace.Contains("Yarn."));

        public void Reset()
        {
            firstError = null;
            stalledSeconds = 0f;
        }

        public void Note(string message) => firstError ??= message;

        /// <summary>멈춘 것으로 판단되면 true.</summary>
        /// <param name="isWaiting">플레이어의 클릭·선택을 기다리는 중이거나 도는 대본이 없다.</param>
        public bool Tick(float deltaSeconds, bool isWaiting)
        {
            if (firstError == null || isWaiting)
            {
                stalledSeconds = 0f;
                return false;
            }
            stalledSeconds += deltaSeconds;
            return stalledSeconds >= StallSeconds;
        }

        public string Explain(string reason) => firstError == null ? reason : $"{reason}\n처음 난 오류: {firstError}";
    }
}
