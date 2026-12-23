using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 배치 UI에서 팔레트 아이콘/그리드 점유 아이콘/드래그 고스트로 공용 사용되는 유닛 아이콘.
    /// 클릭·드래그 이벤트는 직접 처리하지 않고 SetHandlers로 주입된 델리게이트에 그대로 위임한다 —
    /// 실제 배치 규칙 판단(교체/스왑/취소)은 FormationPanel이 담당한다.
    /// 그림이 있는 캐릭터는 아이콘 Image를 투명하게 두고(입력은 계속 받는다) 위에 애니메이션 그림(UnitArtImageView)을 그린다(설계 129 §5.4).
    /// 이동 중 출발 칸은 유닛 종류와 상관없이 반투명 검정 원으로 바꾼다 - 같은 유닛이 이동 아이콘과 두 곳에 보이지 않게.
    /// 칸·고스트는 그림 자리라 그림이 없으면 아이콘 에셋이 아니라 그림 대체 도형(UI 파랑)을 그린다. 팔레트(BindIconOnly)만 아이콘 에셋(설계 130 §6.4).
    /// </summary>
    public class FormationUnitIconView : MonoBehaviour,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private static readonly Color OriginCircleColor = new(0f, 0f, 0f, 0.45f);
        private static readonly Color HiddenIconColor = new(1f, 1f, 1f, 0f);

        [SerializeField] private Image iconImage;
        // 옛 프리팹(그림 자식 없음)이면 null - 그 경우 항상 아이콘만 그린다.
        [SerializeField] private UnitArtImageView artView;

        public IFormationUnit Unit { get; private set; }

        private Action<FormationUnitIconView> onClicked;
        private Action<FormationUnitIconView, PointerEventData> onBeginDrag;
        private Action<PointerEventData> onDrag;
        private Action<PointerEventData> onEndDrag;

        private UnitArtVisual art;
        private bool artStill;
        private bool movingOrigin;

        public void Bind(IFormationUnit unit) => Bind(unit, default, still: false);

        /// <summary>
        /// 유닛과 그림을 한 번에 연결한다. 칸을 다시 그릴 때(배치 편집마다 보이는 칸 전부) 그림을 지웠다 다시 걸면 바뀌지 않은 칸까지 대기가
        /// 처음부터 동시에 재생됐다(설계 130 검진 1번) - 한 번에 넘겨 같은 그림이면 재생을 이어 간다.
        /// </summary>
        public void Bind(IFormationUnit unit, UnitArtVisual newArt, bool still)
        {
            Unit = unit;
            art = newArt;
            artStill = still;
            movingOrigin = false;
            ApplyVisual();
        }

        // 정비창 팔레트 카테고리 행(FormationPaletteRowView, 설계 16번)은 특정 개체가 아니라 카테고리
        // 요약을 표시한다 - 구체적인 IFormationUnit 없이 스프라이트만 필요할 때 쓴다. Unit은 null로
        // 남는다(팔레트에서는 아무도 읽지 않는 값).
        public void BindIconOnly(Sprite icon)
        {
            Unit = null;
            art = default;
            movingOrigin = false;
            if (artView != null) artView.Clear();
            if (iconImage != null)
            {
                iconImage.sprite = icon;
                iconImage.color = Color.white;
            }
        }

        /// <summary>Bind 뒤에 부른다. 그림이 없으면 대체 도형. still = 대기 첫 프레임 정지(드래그 고스트), 아니면 대기 재생(방향 오른쪽).</summary>
        public void BindArt(UnitArtVisual newArt, bool still)
        {
            art = newArt;
            artStill = still;
            ApplyVisual();
        }

        public void SetMovingOrigin(bool isMovingOrigin)
        {
            if (movingOrigin == isMovingOrigin) return;
            movingOrigin = isMovingOrigin;
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            var showArt = !movingOrigin && art.HasArt && artView != null;
            if (showArt)
            {
                if (artStill) artView.ShowFirstFrame(art.Controller, art.Facings, art.Rig);
                else artView.Play(art.Controller, art.Facings, UnitAnimState.Idle, UnitFacingSide.Right, art.Rig);
            }
            else if (artView != null)
            {
                artView.Clear();
            }

            if (iconImage == null) return;
            if (movingOrigin)
            {
                iconImage.sprite = BattlePlaceholderSprite.WhiteCircle;
                iconImage.color = OriginCircleColor;
                return;
            }
            if (showArt && artView.IsShowing)
            {
                // 그림이 있으면 바탕은 투명하게만 - 클릭·드래그 입력은 이 Image가 계속 받는다.
                iconImage.sprite = Unit?.Icon;
                iconImage.enabled = true;
                iconImage.color = HiddenIconColor;
                return;
            }
            art.ApplyPlaceholderTo(iconImage, Unit?.Icon);
        }

        public void SetHandlers(
            Action<FormationUnitIconView> clickHandler,
            Action<FormationUnitIconView, PointerEventData> beginDragHandler,
            Action<PointerEventData> dragHandler,
            Action<PointerEventData> endDragHandler)
        {
            onClicked = clickHandler;
            onBeginDrag = beginDragHandler;
            onDrag = dragHandler;
            onEndDrag = endDragHandler;
        }

        public void SetRaycastTarget(bool raycastTarget)
        {
            if (iconImage != null)
            {
                iconImage.raycastTarget = raycastTarget;
            }
        }

        public void OnPointerClick(PointerEventData eventData) => onClicked?.Invoke(this);

        public void OnBeginDrag(PointerEventData eventData) => onBeginDrag?.Invoke(this, eventData);

        public void OnDrag(PointerEventData eventData) => onDrag?.Invoke(eventData);

        public void OnEndDrag(PointerEventData eventData) => onEndDrag?.Invoke(eventData);
    }
}
