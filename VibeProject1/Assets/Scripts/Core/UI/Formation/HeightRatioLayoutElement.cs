using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 가로 배치 안에서 "부모 높이 × 비율"을 선호 폭으로 알리는 레이아웃 요소(정비창 팔레트 행). 예전에는 AspectRatioFitter가 높이를 보고 폭을
    /// 나중에 바꿨는데, 그 변경이 가로 배치를 다시 계산시키지 않아 해상도가 바뀌어 행이 커지면 위치가 예전 폭 기준으로 남아 아이콘이 겹쳤다
    /// (2026-11-30, 1920×1080 실측 재현). 가로 배치는 폭을 높이보다 먼저 계산하므로 자기 높이가 아니라 부모 높이(앵커로 정해져 이미 확정)에서
    /// 행 높이를 구한다 - 부모가 커지면 배치 그룹이 다시 계산하면서 이 값도 함께 바뀐다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class HeightRatioLayoutElement : UIBehaviour, ILayoutElement
    {
        // 행 높이 상한 - 가로 배치가 높이를 이 값과 남는 높이 중 작은 쪽으로 정한다(childForceExpandHeight 끔).
        [SerializeField] private float maxHeight = 116f;
        // 폭 ÷ 높이.
        [SerializeField] private float widthPerHeight = 96f / 116f;

        public float minWidth => preferredWidth;
        public float preferredWidth => RowHeight * widthPerHeight;
        public float flexibleWidth => -1f;
        public float minHeight => -1f;
        public float preferredHeight => maxHeight;
        public float flexibleHeight => -1f;
        // 같은 오브젝트의 LayoutElement(옛 설치분의 preferredHeight)보다 먼저 쓰이게.
        public int layoutPriority => 2;

        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }

        private float RowHeight
        {
            get
            {
                if (transform.parent is not RectTransform parent) return maxHeight;
                var group = parent.GetComponent<LayoutGroup>();
                var available = parent.rect.height - (group != null ? group.padding.vertical : 0);
                return Mathf.Max(0f, Mathf.Min(maxHeight, available));
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }

        protected override void OnDisable()
        {
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
            base.OnDisable();
        }
    }
}
