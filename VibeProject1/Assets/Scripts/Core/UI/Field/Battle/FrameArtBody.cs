using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 프레임 방식 몸체 - 유닛 프리팹의 그림 자식(SpriteRenderer 1개 + Animator). 설계 153 이전 유닛 뷰 코드를 그대로 옮긴 것이라
    /// 그림 방식이 Frames면 화면이 현행과 같아야 한다(설계 153 §2 실패 조건).
    /// </summary>
    internal sealed class FrameArtBody : IUnitArtBody
    {
        private static readonly int FlashPropertyId = Shader.PropertyToID("_Flash");
        private static readonly int ShadePropertyId = Shader.PropertyToID("_Shade");

        private readonly SpriteRenderer renderer;
        private readonly Animator animator;
        private readonly MaterialPropertyBlock flashBlock = new();

        public FrameArtBody(SpriteRenderer renderer, Animator animator)
        {
            this.renderer = renderer;
            this.animator = animator;
        }

        public void Show(RuntimeAnimatorController controller)
        {
            renderer.enabled = true;
            animator.enabled = true;
            animator.runtimeAnimatorController = controller;
            animator.speed = 1f;
        }

        // 그림 없는 유닛에 재사용되면 옛 컨트롤러를 든 채 속도 0으로 남아도 매 프레임 평가 비용이 든다 - 컴포넌트째 끈다.
        public void Hide()
        {
            renderer.enabled = false;
            animator.enabled = false;
        }

        public void Play(int stateHash, float normalizedTime) => animator.Play(stateHash, 0, normalizedTime);
        public float NormalizedTime => animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        public void SetFlip(bool flip) => renderer.flipX = flip;

        public void SetFlash(float amount) => SetFloat(FlashPropertyId, amount);
        public void SetShade(float amount) => SetFloat(ShadePropertyId, amount);

        private void SetFloat(int propertyId, float amount)
        {
            renderer.GetPropertyBlock(flashBlock);
            flashBlock.SetFloat(propertyId, amount);
            renderer.SetPropertyBlock(flashBlock);
        }

        public Color Color
        {
            get => renderer.color;
            set => renderer.color = value;
        }

        public void SetSortingOrder(int order) => renderer.sortingOrder = order;
        public void Freeze() => animator.speed = 0f;
    }
}
