using System.Collections;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 메뉴 버튼 강조(기획 135 §5.1) - 크게 확대된 반투명 버튼 그림이 자리로 줄어든 뒤, 멈출 때까지 커지며 투명해지는 효과를 반복한다.
    /// 원래 버튼은 건드리지 않고 겹쳐 둔 그림만 움직인다.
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

        private Coroutine running;

        public void Play()
        {
            Stop();
            ghost.gameObject.SetActive(true);
            running = StartCoroutine(Run());
        }

        public void Stop()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            ghost.gameObject.SetActive(false);
        }

        private IEnumerator Run()
        {
            yield return Tween(introSeconds, t => Apply(Mathf.Lerp(introScale, 1f, 1f - (1f - t) * (1f - t)), startAlpha * t));
            while (true) yield return Tween(pulseSeconds, t => Apply(Mathf.Lerp(1f, pulseScale, t), startAlpha * (1f - t)));
        }

        private static IEnumerator Tween(float seconds, System.Action<float> apply)
        {
            for (var t = 0f; t < seconds; t += GameTime.UnscaledDelta)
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
