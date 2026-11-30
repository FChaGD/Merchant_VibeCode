using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 정비창(UGUI)에서 유닛 애니메이션을 재생한다(설계 129 §5.4, 접근안 A). 내보낸 클립은 SpriteRenderer의 그림을 바꾸도록 만들어져 Image에는
    /// 직접 걸 수 없어서, 숨긴 자식의 SpriteRenderer(꺼짐)+Animator가 전투와 같은 Override를 재생하고 그 그림을 프레임 끝에 Image로 복사한다 -
    /// 정본(Unity 클립)·방향 규칙을 전투와 공유하기 위해서다. Animator는 렌더러가 꺼져 있어도 돌도록 AlwaysAnimate.
    /// 그림 Image는 입력을 받지 않는다(아래 아이콘·원이 클릭·드래그를 받는다). 크기·위치는 규격 통일된 그림의 기준점·밀도로 정한다.
    /// </summary>
    public class UnitArtImageView : MonoBehaviour
    {
        // 그림 1m(몸 높이)를 이 오브젝트 높이의 몇 배로 그릴지 - 이 오브젝트는 칸 아이콘(칸의 80%)·이동 아이콘(칸의 60%) 크기를 따라간다.
        private const float MetersToBoxHeight = 1f;

        [SerializeField] private Image artImage;
        [SerializeField] private SpriteRenderer proxyRenderer;
        [SerializeField] private Animator proxyAnimator;

        private RuntimeAnimatorController controller;
        private UnitArtFacings facings;
        private readonly bool[] hasLeftClip = new bool[3];
        private readonly bool[] hasRightClip = new bool[3];
        private UnitAnimState state;
        private UnitFacingSide side = UnitFacingSide.Right;
        private UnitDirectionalClip playingClip;
        private Sprite shownSprite;
        private float laidOutBoxHeight;
        private bool still;
        private bool animatorReset;

        public bool IsShowing => controller != null;

        /// <summary>대기·걷기를 재생한다. 같은 상태·방향이면 다시 시작하지 않는다(매 프레임 불려도 된다).</summary>
        public void Play(RuntimeAnimatorController newController, UnitArtFacings newFacings, UnitAnimState newState, UnitFacingSide newSide)
        {
            var rebound = Bind(newController, newFacings);
            if (controller == null) return;
            var wasStill = still;
            still = false;
            proxyAnimator.enabled = true;
            proxyAnimator.speed = 1f;
            if (rebound || wasStill || animatorReset || newState != state)
            {
                animatorReset = false;
                state = newState;
                side = newSide;
                PlayFrom(0f);
                return;
            }
            SetSide(newSide);
        }

        /// <summary>대기 첫 프레임 정지(드래그 고스트, 설계 129 §3) - 한 번 평가해 그림을 복사한 뒤 Animator를 끈다.</summary>
        public void ShowFirstFrame(RuntimeAnimatorController newController, UnitArtFacings newFacings)
        {
            // 도착 표시는 매 프레임 다시 그려진다 - 같은 유닛의 정지 그림이면 Animator를 다시 평가하지 않는다.
            if (still && newController != null && newController == controller) return;
            Bind(newController, newFacings);
            if (controller == null) return;
            still = true;
            state = UnitAnimState.Idle;
            side = UnitFacingSide.Right;
            proxyAnimator.enabled = true;
            PlayFrom(0f);
            proxyAnimator.Update(0f);
            CopySprite();
            proxyAnimator.enabled = false;
        }

        /// <summary>걷는 중 방향만 바뀌면 같은 칸이면 반전만, 다른 칸이면 진행 위치를 유지해 이어 재생(걸음 박자 유지, 전투 뷰와 같은 규칙).</summary>
        public void SetSide(UnitFacingSide newSide)
        {
            if (controller == null || still || newSide == side) return;
            side = newSide;
            var (clip, flip) = Choose();
            SetFlip(flip);
            if (clip == playingClip) return;
            PlayFrom(proxyAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f);
        }

        /// <summary>그림 불투명도(도착 표시 0.5, 설계 129 후속). 반투명 표시는 그림 Image에만 곱한다 - 아이콘·글자에는 영향 없음.</summary>
        public void SetAlpha(float alpha)
        {
            if (artImage == null) return;
            var color = artImage.color;
            color.a = alpha;
            artImage.color = color;
        }

        public void Clear()
        {
            controller = null;
            shownSprite = null;
            still = false;
            if (proxyAnimator != null)
            {
                proxyAnimator.runtimeAnimatorController = null;
                proxyAnimator.enabled = false;
            }
            if (artImage != null)
            {
                artImage.sprite = null;
                artImage.enabled = false;
            }
        }

        // 컨트롤러가 바뀌었을 때만 방향 칸 유무를 다시 조회한다 - 아이콘 풀이 다른 유닛에 재사용될 때.
        private bool Bind(RuntimeAnimatorController newController, UnitArtFacings newFacings)
        {
            if (newController == null || artImage == null || proxyAnimator == null || proxyRenderer == null)
            {
                Clear();
                return false;
            }
            facings = newFacings;
            if (newController == controller) return false;
            controller = newController;
            foreach (UnitAnimState s in System.Enum.GetValues(typeof(UnitAnimState)))
            {
                hasLeftClip[(int)s] = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.StateOf(s, UnitDirectionalClip.Left));
                hasRightClip[(int)s] = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.StateOf(s, UnitDirectionalClip.Right));
            }
            proxyRenderer.enabled = false;
            proxyAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            proxyAnimator.runtimeAnimatorController = controller;
            shownSprite = null;
            artImage.enabled = true;
            return true;
        }

        private void PlayFrom(float normalizedTime)
        {
            var (clip, flip) = Choose();
            playingClip = clip;
            SetFlip(flip);
            proxyAnimator.Play(UnitAnimatorNames.HashOf(state, clip), 0, normalizedTime);
        }

        private (UnitDirectionalClip clip, bool flip) Choose() =>
            UnitDirectionalClipRule.Choose(side, facings.For(state), hasLeftClip[(int)state], hasRightClip[(int)state]);

        private void SetFlip(bool flip)
        {
            var scale = artImage.rectTransform.localScale;
            scale.x = flip ? -1f : 1f;
            artImage.rectTransform.localScale = scale;
        }

        // 숨겨지면(이동 아이콘·칸 아이콘 풀 반환, 패널 닫힘) Animator가 기본 상태(대기)로 돌아간다. 기억한 상태는 그대로라 다시 보일 때
        // 같은 상태 Play를 무시해 걷기 대신 대기가 재생됐다(2026-11-30 Field 재배치 두 번째 이동부터) - 다음 Play가 반드시 다시 걸게 한다.
        private void OnDisable() => animatorReset = true;

        private void LateUpdate()
        {
            if (controller == null) return;
            if (!still)
            {
                CopySprite();
                return;
            }
            // 정지 그림은 Animator가 꺼져 그림이 그대로지만, 상자가 커지거나 줄면(배틀 테스트 고스트 줌) 다시 배치한다.
            var boxHeight = ((RectTransform)transform).rect.height;
            if (shownSprite != null && !Mathf.Approximately(boxHeight, laidOutBoxHeight)) Layout(shownSprite, boxHeight);
        }

        private void CopySprite()
        {
            var sprite = proxyRenderer.sprite;
            var boxHeight = ((RectTransform)transform).rect.height;
            if (sprite == shownSprite && Mathf.Approximately(boxHeight, laidOutBoxHeight)) return;
            shownSprite = sprite;
            artImage.sprite = sprite;
            artImage.enabled = sprite != null;
            if (sprite != null) Layout(sprite, boxHeight);
        }

        // 규격 통일(설계 129 §5.5)로 종류 안 모든 프레임의 크기·밀도·기준점이 같아 동작이 바뀌어도 위치가 튀지 않는다.
        // 그림 기준점(몸 가운데)을 상자 중심에 둔다.
        private void Layout(Sprite sprite, float boxHeight)
        {
            laidOutBoxHeight = boxHeight;
            var rect = artImage.rectTransform;
            var pixelsPerMeter = boxHeight * MetersToBoxHeight;
            var sizeMeters = sprite.rect.size / sprite.pixelsPerUnit;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            rect.sizeDelta = sizeMeters * pixelsPerMeter;
            rect.anchoredPosition = Vector2.zero;
        }
    }
}
