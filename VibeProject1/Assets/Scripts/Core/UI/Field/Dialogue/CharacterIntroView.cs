using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 인물 등장 연출 화면(설계 140 §6). 불투명 배경이 같은 캔버스의 다른 UI를 가린다(연출 요소 외 UI 숨김). 순서: 전신 그림이 오른쪽에서 중앙으로 →
    /// 상체 확대(흑백·단색 필터)가 뒤에서 좌우로 천천히 미끄러짐 → 이름(워드아트, 없으면 글자). 애니메이션이 끝난 뒤의 클릭만 받아 닫는다(연타 방지).
    /// 시간은 실제 시간 기준 - 디버그 배속(Time.timeScale)과 무관하게 같은 길이로 보인다.
    /// 그림은 인물 그림 자산(IllustrationKey), 이름 그림은 IntroName 키로 같은 자산에서 찾는다 - 없으면 Placeholder 색·IntroName 글자(빈칸이면 인물 이름).
    /// </summary>
    public class CharacterIntroView : MonoBehaviour, ICharacterIntroPresenter
    {
        [SerializeField] private GameObject root;
        [SerializeField] private FieldDialogueClickCatcher clickCatcher;
        [SerializeField] private RectTransform figureRect;
        [SerializeField] private Image figure;
        [SerializeField] private RectTransform cropRect;
        [SerializeField] private RawImage crop;
        [SerializeField] private Image nameArt;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private CanvasGroup nameGroup;
        [SerializeField] private DialoguePortraitCatalog portraits;
        [SerializeField] private float figureSeconds = 1.6f;
        [SerializeField] private float cropSeconds = 2.4f;
        [SerializeField] private float nameSeconds = 0.5f;
        [SerializeField] private float cropSlidePixels = 60f;

        private IEncounterContentReader content;
        private Func<string, string> nameOf;
        private IMenuButtonVisibility menuButton; // Bootstrap 캔버스라 이 화면이 덮지 못한다
        private bool menuHidden;
        private Material filterMaterial; // 복제본 - 공용 머티리얼 파일에 인물별 값이 저장되지 않게
        private Action pending;
        private bool clickable;

        public bool IsAvailable => this != null && isActiveAndEnabled;

        public void Configure(IEncounterContentReader content, Func<string, string> nameOf, IMenuButtonVisibility menuButton)
        {
            this.menuButton = menuButton;
            this.content = content;
            this.nameOf = nameOf;
        }

        private void OnEnable()
        {
            if (clickCatcher != null) clickCatcher.Clicked += HandleClicked;
        }

        private void OnDisable()
        {
            if (clickCatcher != null) clickCatcher.Clicked -= HandleClicked;
            // 씬이 내려가 연출이 끊기면 대본을 막지 않게 끝을 알린다.
            Finish();
        }

        private void OnDestroy()
        {
            if (filterMaterial != null) Destroy(filterMaterial);
        }

        public void Play(string personId, Action onDone)
        {
            pending = onDone;
            clickable = false;
            PersonEntry person = null;
            content?.TryGetPerson(personId, out person);
            CharacterIntroSpec.TryParseCrop(person?.IntroCrop, out var cropArea);
            CharacterIntroSpec.TryParseFilter(person?.IntroFilter, out var filter);

            Sprite sprite = null;
            var hasSprite = portraits != null && person != null && portraits.TryGet(person.IllustrationKey, out sprite);
            var placeholder = SpeakerPresentation.ColorOf(personId);
            figure.sprite = hasSprite ? sprite : null;
            figure.preserveAspect = hasSprite;
            figure.color = hasSprite ? Color.white : placeholder;

            crop.texture = hasSprite ? sprite.texture : null;
            crop.uvRect = hasSprite ? CropUv(sprite, cropArea) : new Rect(0, 0, 1, 1);
            crop.color = hasSprite ? Color.white : placeholder;
            if (filterMaterial == null) crop.material = filterMaterial = new Material(crop.material);
            filterMaterial.SetFloat("_GrayAmount", filter.GrayAmount);
            filterMaterial.SetColor("_TintColor", filter.Tint);

            Sprite art = null;
            var hasArt = portraits != null && person != null && portraits.TryGet(person.IntroName, out art);
            nameArt.gameObject.SetActive(hasArt);
            if (hasArt) nameArt.sprite = art;
            nameText.gameObject.SetActive(!hasArt);
            nameText.text = !string.IsNullOrEmpty(person?.IntroName) ? person.IntroName : nameOf?.Invoke(personId) ?? personId;

            root.SetActive(true);
            SetMenuHidden(true);
            StopAllCoroutines();
            StartCoroutine(Animate());
        }

        // 스프라이트가 아틀라스 안의 일부일 수 있어 텍스처 좌표로 바꿔 자른다.
        private static Rect CropUv(Sprite sprite, Rect area)
        {
            var tex = sprite.texture;
            var r = sprite.textureRect;
            return new Rect((r.x + area.x * r.width) / tex.width, (r.y + area.y * r.height) / tex.height, area.width * r.width / tex.width, area.height * r.height / tex.height);
        }

        private IEnumerator Animate()
        {
            var width = ((RectTransform)root.transform).rect.width;
            nameGroup.alpha = 0f;
            crop.gameObject.SetActive(false);
            yield return Tween(figureSeconds, t => figureRect.anchoredPosition = new Vector2(Mathf.Lerp(width * 0.5f, 0f, Ease(t)), 0f));

            crop.gameObject.SetActive(true);
            yield return Tween(cropSeconds, t => cropRect.anchoredPosition = new Vector2(Mathf.Lerp(-cropSlidePixels, cropSlidePixels, t), 0f));

            yield return Tween(nameSeconds, t => nameGroup.alpha = t);
            clickable = true;
        }

        private static IEnumerator Tween(float seconds, Action<float> apply)
        {
            var elapsed = 0f;
            while (elapsed < seconds)
            {
                apply(seconds > 0f ? elapsed / seconds : 1f);
                yield return null;
                elapsed += GameTime.UnscaledDelta;
            }
            apply(1f);
        }

        private static float Ease(float t) => 1f - (1f - t) * (1f - t);

        private void HandleClicked()
        {
            if (!clickable) return;
            root.SetActive(false);
            Finish();
        }

        private void SetMenuHidden(bool hidden)
        {
            if (menuHidden == hidden) return;
            menuHidden = hidden;
            menuButton?.SetVisible(!hidden);
        }

        private void Finish()
        {
            SetMenuHidden(false);
            clickable = false;
            var callback = pending;
            pending = null;
            callback?.Invoke();
        }
    }
}
