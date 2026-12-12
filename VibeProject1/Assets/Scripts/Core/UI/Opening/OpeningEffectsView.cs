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
    public class OpeningEffectsView : MonoBehaviour, IOpeningEffectsView, IHubBackdrop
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
        // 화면 전체 장막(설계 149 §4.2) - 모든 레이어 위. 클릭을 받아 덮인 동안 아래 화면이 눌리지 않게 한다.
        [SerializeField] private Image curtain;

        private float dimAlpha;
        private bool uiHidden;
        private IMenuButtonVisibility menuButton;
        private Coroutine fade;
        private Coroutine pulse;
        private Coroutine curtainFade;
        private bool curtainShown;

        private void Awake() => dimAlpha = dialogueDim.color.a;

        public string BackgroundKey { get; private set; }

        public void ShowBackground(string key)
        {
            if (this == null || BackgroundKey == key) return;   // Hub 언로드 뒤의 화면 닫힘 신호
            if (key != null)
            {
                SetBackground(key, 0f, null);
                return;
            }
            if (fade != null) StopCoroutine(fade);
            fade = null;
            BackgroundKey = null;
            current.gameObject.SetActive(false);
            next.gameObject.SetActive(false);
        }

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
            BackgroundKey = key;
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
            RefreshMenuButton();
        }

        public void SetCurtain(bool covered, float seconds, Action onDone)
        {
            if (curtain == null)
            {
                Debug.LogWarning("화면 장막이 없어 페이드를 건너뛴다(Tools > Game > Build Hub Scene).");
                onDone?.Invoke();
                return;
            }
            if (curtainFade != null) StopCoroutine(curtainFade);
            curtainFade = null;
            if (seconds <= 0f)
            {
                FinishCurtain(covered, onDone);
                return;
            }
            if (!curtainShown) SetAlpha(curtain, 0f);
            ShowCurtain(true);
            curtainFade = StartCoroutine(FadeCurtain(covered, seconds, onDone));
        }

        private IEnumerator FadeCurtain(bool covered, float seconds, Action onDone)
        {
            var from = curtain.color.a;
            var to = covered ? 1f : 0f;
            for (var t = 0f; t < seconds; t += GameTime.UnscaledDelta)
            {
                SetAlpha(curtain, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            curtainFade = null;
            FinishCurtain(covered, onDone);
        }

        private void FinishCurtain(bool covered, Action onDone)
        {
            SetAlpha(curtain, covered ? 1f : 0f);
            ShowCurtain(covered);
            onDone?.Invoke();
        }

        private void ShowCurtain(bool shown)
        {
            curtainShown = shown;
            curtain.gameObject.SetActive(shown);
            RefreshMenuButton();
        }

        // 메뉴 버튼은 다른 캔버스라 장막이 덮지 못한다 - 감추는 두 이유(배경 전환·장막) 중 하나라도 있으면 숨긴다.
        private void RefreshMenuButton() => menuButton?.SetVisible(!uiHidden && !curtainShown);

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
            curtainFade = null;
            if (curtainShown)
            {
                curtainShown = false;
                if (curtain != null) curtain.gameObject.SetActive(false);
                RefreshMenuButton();
            }
            if (uiHidden) SetUIHidden(false); // 메뉴 버튼은 Hub보다 오래 산다
            fade = null;
            pulse = null;
        }
    }
}
