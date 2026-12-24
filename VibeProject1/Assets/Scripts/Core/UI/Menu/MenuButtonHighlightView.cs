using System.Collections;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 메뉴 버튼 강조(기획 135 §5.1) - 크게 확대된 반투명 버튼 그림이 자리로 줄어든 뒤, 멈출 때까지 커지며 투명해지는 효과를 반복한다.
    /// 원래 버튼은 건드리지 않고 겹쳐 둔 그림만 움직인다. 펄스는 투명에서 시작해 투명으로 끝난다 - 반복·종료 지점에서 그림이 갑자기 나타나거나 끊기지 않게.
    /// </summary>
    public class MenuButtonHighlightView : MonoBehaviour
    {
        [SerializeField] private RectTransform ghost;
        [SerializeField] private CanvasGroup ghostGroup;
        [SerializeField] private float introSeconds = 0.6f;
        [SerializeField] private float introScale = 8f;
        [SerializeField] private float pulseSeconds = 1.2f;
        [SerializeField] private float pulseScale = 2.2f;
        [SerializeField] private float startAlpha = 0.7f;
        /// <summary>메뉴 화면 안의 강조용 - 메뉴가 열리면 게임 시간이 멈추므로 실제 시간으로 움직인다.</summary>
        [SerializeField] private bool runsWhilePaused;

        private const float FadeInRatio = 0.25f;

        private Coroutine running;

        /// <summary>멈출 때까지 반복한다.</summary>
        public void Play() => Begin(0);

        /// <summary>정해진 시간에 가장 가까운 횟수만큼만 펄스하고 스스로 끝난다 - 시간으로 자르면 펄스 중간에 끊긴다.</summary>
        public void PlayFor(float seconds) => Begin(PulseCount(seconds, introSeconds, pulseSeconds));

        public static int PulseCount(float seconds, float introSeconds, float pulseSeconds)
            => Mathf.Max(1, Mathf.RoundToInt((seconds - introSeconds) / pulseSeconds));

        /// <summary>펄스 한 번의 진하기(0~1) - 짧게 떠오르고 천천히 사라진다. 진입 연출 뒤 첫 펄스는 이미 떠 있으므로 떠오르기를 뺀다.</summary>
        public static float Envelope(float t, bool fadeIn)
        {
            if (fadeIn && t < FadeInRatio) return Mathf.SmoothStep(0f, 1f, t / FadeInRatio);
            return Mathf.SmoothStep(1f, 0f, fadeIn ? (t - FadeInRatio) / (1f - FadeInRatio) : t);
        }

        // pulses가 0이면 멈출 때까지 반복한다.
        private void Begin(int pulses)
        {
            Stop();
            Apply(1f, 0f); // 지난번 모습이 첫 프레임에 비치지 않게
            ghost.gameObject.SetActive(true);
            running = StartCoroutine(Run(pulses));
        }

        public void Stop()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            ghost.gameObject.SetActive(false);
        }

        private IEnumerator Run(int pulses)
        {
            yield return Tween(introSeconds, t => Apply(Mathf.Lerp(introScale, 1f, 1f - (1f - t) * (1f - t)), startAlpha * t));
            for (var i = 0; pulses == 0 || i < pulses; i++)
            {
                var fadeIn = i > 0 || introSeconds <= 0f;
                yield return Tween(pulseSeconds, t => Apply(Mathf.Lerp(1f, pulseScale, 1f - (1f - t) * (1f - t)), startAlpha * Envelope(t, fadeIn)));
            }
            Stop();
        }

        private IEnumerator Tween(float seconds, System.Action<float> apply)
        {
            for (var t = 0f; t < seconds; t += runsWhilePaused ? Time.unscaledDeltaTime : GameTime.UnscaledDelta)
            {
                apply(t / seconds);
                yield return null;
            }
        }

        private void Apply(float scale, float alpha)
        {
            ghost.localScale = new Vector3(scale, scale, 1f);
            ghostGroup.alpha = alpha;
        }
    }
}
