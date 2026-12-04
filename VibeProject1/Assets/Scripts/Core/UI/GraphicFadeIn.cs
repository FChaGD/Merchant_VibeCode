using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 해금으로 드러나는 요소의 페이드 인. 그래픽 색의 알파에 건다 - CanvasGroup은 해금 숨김 규칙이, 렌더러 알파는 버튼 색 전환이 덮어쓴다.
    /// Run은 시작한 그 프레임에 0으로 내린다 - 요소가 보이게 되는 신호와 같은 프레임에 시작해야 100%로 한 번 번쩍이지 않는다.
    /// </summary>
    public sealed class GraphicFadeIn
    {
        private readonly List<(Graphic graphic, float alpha)> graphics = new();

        public GraphicFadeIn(Component root)
        {
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true)) graphics.Add((graphic, graphic.color.a));
        }

        /// <summary>0 = 안 보임, 1 = 원래 알파.</summary>
        public void Set(float ratio)
        {
            foreach (var (graphic, alpha) in graphics)
            {
                if (graphic == null) continue; // 씬 언로드
                var color = graphic.color;
                color.a = alpha * ratio;
                graphic.color = color;
            }
        }

        public IEnumerator Run(float seconds)
        {
            for (var t = 0f; t < seconds; t += GameTime.UnscaledDelta)
            {
                Set(t / seconds);
                yield return null;
            }
            Set(1f);
        }
    }
}
