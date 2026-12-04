using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 오프닝 배경·비네팅(설계 141 §5.4·§5.6). 배경은 Hub 배경 위에 덮는 두 장(현재·다음)을 교차 페이드한다 - Hub 배경 자체는 건드리지 않아 다음 Hub 로드(첫 마을)는
    /// 원래 배경이다. 키 → 그림은 직렬화 목록에서 찾고, 그림이 없으면 Placeholder 색을 쓴다(낯선 숲 그림 생성 전). 비네팅은 가장자리 이미지의 알파 점멸(후처리 없음).
    /// 시간은 실제 시간 기준.
    /// </summary>
    public class OpeningEffectsView : MonoBehaviour, IOpeningEffectsView
    {
        [Serializable]
        public struct BackgroundEntry
        {
            public string Key;
            public Sprite Sprite;
            public Color Color;
        }

        [SerializeField] private Image current;
        [SerializeField] private Image next;
        [SerializeField] private Image vignette;
        [SerializeField] private List<BackgroundEntry> backgrounds = new();
        [SerializeField] private Color vignetteColor = new(0f, 0f, 0f, 1f);
        [SerializeField] private Color redVignetteColor = new(0.55f, 0f, 0f, 1f);
        [SerializeField] private float pulseSeconds = 1.6f;
        [SerializeField] private float pulseMinAlpha = 0.25f;
        [SerializeField] private float pulseMaxAlpha = 0.85f;

        [SerializeField] private CanvasGroup dialogueGroup; // 이벤트 대화 화면(어둡게 깔린 배경 포함)

        [SerializeField] private Image dialogueDim;

        private float dimAlpha;
        private bool uiHidden;
        private IMenuButtonVisibility menuButton;
        private Coroutine fade;
        private Coroutine pulse;

        private void Awake() => dimAlpha = dialogueDim.color.a;

        public void BindMenuButton(IMenuButtonVisibility visibility) => menuButton = visibility;

        public void SetBackground(string key, float fadeSeconds, Action onDone)
        {
            if (!TryFind(key, out var entry))
            {
                Debug.LogWarning($"<<bg {key}>>: 배경 키가 없다 - 건너뜀");
                onDone?.Invoke();
                return;
            }
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Fade(entry, fadeSeconds, onDone));
        }

        // 오브젝트는 켜 둔다 - 이 막이 대사 넘기기 클릭을 받는다.
        public void SetDialogueDim(bool shown) => SetAlpha(dialogueDim, shown ? dimAlpha : 0f);

        public void SetVignette(OpeningVignette mode)
        {
            if (pulse != null) StopCoroutine(pulse);
            pulse = null;
            vignette.gameObject.SetActive(mode != OpeningVignette.Off);
            if (mode == OpeningVignette.Off) return;
            var color = mode == OpeningVignette.Red ? redVignetteColor : vignetteColor;
            pulse = StartCoroutine(Pulse(color));
        }

        private bool TryFind(string key, out BackgroundEntry entry)
        {
            foreach (var e in backgrounds)
            {
                if (e.Key != key) continue;
                entry = e;
                return true;
            }
            entry = default;
            return false;
        }

        private static void Apply(Image image, BackgroundEntry entry, float alpha)
        {
            image.sprite = entry.Sprite;
            var color = entry.Sprite != null ? Color.white : entry.Color;
            color.a = alpha;
            image.color = color;
            image.gameObject.SetActive(true);
        }

        private IEnumerator Fade(BackgroundEntry entry, float seconds, Action onDone)
        {
            Apply(next, entry, 0f);
            for (var t = 0f; t < seconds; t += GameTime.UnscaledDelta)
            {
                SetAlpha(next, t / seconds);
                yield return null;
            }
            Apply(current, entry, 1f);
            next.gameObject.SetActive(false);
            fade = null;
            onDone?.Invoke();
        }

        // 클릭 막기는 그대로 둔다 - 감춘 동안 아래 Hub 버튼이 눌리지 않게.
        public void SetUIHidden(bool hidden)
        {
            uiHidden = hidden;
            if (dialogueGroup != null) dialogueGroup.alpha = hidden ? 0f : 1f;
            menuButton?.SetVisible(!hidden);
        }

        private IEnumerator Pulse(Color color)
        {
            for (var t = 0f; ; t += GameTime.UnscaledDelta)
            {
                var k = (Mathf.Sin(t / pulseSeconds * Mathf.PI * 2f) + 1f) * 0.5f;
                color.a = Mathf.Lerp(pulseMinAlpha, pulseMaxAlpha, k);
                vignette.color = color;
                yield return null;
            }
        }

        private static void SetAlpha(Image image, float alpha)
        {
            var c = image.color;
            c.a = alpha;
            image.color = c;
        }

        // 비활성화되면 코루틴이 멈춘다 - 기다리던 `bg` 명령은 Hub 언로드로 대본이 함께 중단된다.
        private void OnDisable()
        {
            if (uiHidden) SetUIHidden(false); // 메뉴 버튼은 Hub보다 오래 산다
            fade = null;
            pulse = null;
        }
    }
}
