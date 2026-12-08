using System.Collections;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 이동 게이지 강조(대본 명령 `gauge_pulse`, 설계 145 §5.1) - 게이지 위 고스트를 3초 동안 확대+투명 펄스. 펄스 자체는 메뉴 버튼 강조(MenuButtonHighlightView)를
    /// 값만 바꿔 재사용하고, 여기서는 정해진 시간 뒤 멈추는 것만 맡는다 - 메뉴 강조는 누를 때까지 계속 도는 동작이라서다.
    /// </summary>
    public class ProgressGaugePulseView : MonoBehaviour, IGaugePulseView
    {
        [SerializeField] private MenuButtonHighlightView highlight;
        [SerializeField] private float seconds = 3f;

        private Coroutine stopRoutine;

        public void Pulse()
        {
            // 라우터는 Bootstrap 상주라 Field 언로드 뒤에도 이 화면을 쥐고 있을 수 있다 - 파괴된 화면이면 무시한다.
            if (this == null || highlight == null || !isActiveAndEnabled) return;
            if (stopRoutine != null) StopCoroutine(stopRoutine);
            highlight.Play();
            stopRoutine = StartCoroutine(StopAfter());
        }

        private IEnumerator StopAfter()
        {
            for (var t = 0f; t < seconds; t += GameTime.UnscaledDelta) yield return null;
            stopRoutine = null;
            highlight.Stop();
        }

        private void OnDisable()
        {
            stopRoutine = null;
            if (highlight != null) highlight.Stop();
        }
    }
}
