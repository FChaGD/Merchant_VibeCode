using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 상행 진행 게이지 표시 전담. ISessionState를 직접 구독하지 않는 순수 뷰다 - FieldUIController가
    /// 이벤트를 받아 SetProgress를 호출한다. 구간 라벨("구간 n/N · 등급", Docs/설계/76번 §7.2)도 함께 든다.
    /// </summary>
    public class FieldProgressGaugeView : MonoBehaviour
    {
        [SerializeField] private Image fillImage;
        [SerializeField] private TMP_Text legLabel;
        [SerializeField] private float fadeInSeconds = 5f;

        private GraphicFadeIn fade;
        private Coroutine fadeRoutine;

        /// <summary>페이드 인 전 상태로 감춘다. 진행 표시(SetProgress)는 그대로 갱신된다.</summary>
        public void PrepareFadeIn()
        {
            fade ??= new GraphicFadeIn(this);
            fade.Set(0f);
        }

        public void FadeIn()
        {
            if (isActiveAndEnabled) fadeRoutine = StartCoroutine(fade.Run(fadeInSeconds));
            else fade.Set(1f);
        }

        // 페이드 도중 꺼지면(전투 전환 등) 코루틴이 멈춘다 - 다시 켜졌을 때 흐린 채 남지 않게 한다. 시작 전에는 감춘 채 둔다.
        private void OnDisable()
        {
            if (fadeRoutine == null) return;
            fadeRoutine = null;
            fade.Set(1f);
        }

        public void SetLegLabel(string text)
        {
            if (legLabel != null) legLabel.text = text;
        }

        public void SetProgress(float progress)
        {
            if (fillImage != null)
            {
                fillImage.fillAmount = Mathf.Clamp01(progress);
            }
        }
    }
}
