using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 그림 자리(정비창 칸·이동 중·고스트·도착 표시·정보 패널, 배틀 테스트 팔레트) 하나를 그리는 데 필요한 것(설계 130 §6.4) -
    /// 그림이 있으면 Controller, 없으면 흰 대체 도형(Placeholder)을 바탕 Image에 UI 색으로 그린다. 표시 지점마다 분기를 반복하지 않게 묶었다.
    /// </summary>
    public readonly struct UnitArtVisual
    {
        public RuntimeAnimatorController Controller { get; }
        public UnitArtFacings Facings { get; }
        public Sprite Placeholder { get; }
        /// <summary>파츠 방식이면 파츠 프리팹(설계 153 §6.3), 프레임·그림 없음이면 null.</summary>
        public GameObject Rig { get; }

        public UnitArtVisual(RuntimeAnimatorController controller, UnitArtFacings facings, Sprite placeholder, GameObject rig = null)
        {
            Rig = rig;
            Controller = controller;
            Facings = facings;
            Placeholder = placeholder;
        }

        public bool HasArt => Controller != null;

        /// <summary>
        /// 그림이 없을 때 바탕 Image에 대체 도형을 UI 색(alpha 곱)으로 그린다. 대체 도형이 없으면(옛 씬 - 라이브러리 미배선) fallbackIcon을 흰색 곱으로,
        /// 그것도 없으면 기본 흰 사각형을 UI 색으로(설계 130 검진 6번) - 바탕을 끄면 정비창 칸 아이콘이 클릭·드래그 입력을 잃는다.
        /// </summary>
        public void ApplyPlaceholderTo(Image image, Sprite fallbackIcon, float alpha = 1f)
        {
            if (image == null) return;
            var useIcon = Placeholder == null && fallbackIcon != null;
            var tint = useIcon ? Color.white : UnitArtSource.UiPlaceholderTint;
            tint.a *= alpha;
            image.sprite = Placeholder != null ? Placeholder : useIcon ? fallbackIcon : BattlePlaceholderSprite.WhiteSquare;
            image.color = tint;
            image.enabled = true;
        }
    }
}
