using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// AI 생성 프레임(기획 117번)을 Image·버튼에 입히는 공용 조작 - Hub·Field 아트 적용(HubArtSkinBuilder·FieldArtSkinBuilder)이 함께 쓴다.
    /// 구조 빌더(버튼을 만드는 곳)가 15곳 넘게 흩어져 있어 각 빌더를 고치지 않고, 빌드가 끝난 뒤 이 조작으로 덮어쓴다.
    /// </summary>
    internal static class UIArtSkin
    {
        // 9-slice 테두리를 화면에서 얼마나 얇게 그릴지(값이 클수록 얇다). 저장본 테두리 36~44px을 그대로 그리면
        // 높이 32~50px인 HUD·작은 버튼에서 테두리가 가운데를 다 덮는다.
        private const float PanelBorderScale = 3f;
        private const float ButtonBorderScale = 4f;

        // 버튼 글자가 둥근 가죽 테두리 위로 넘치지 않게 하는 안쪽 여백(좌·상·우·하). 원래 글자 상자는 버튼 전체라 단색 사각형에선
        // 문제가 없었지만 프레임에선 글자가 테두리를 덮는다(2026-11-23 인게임 확인).
        private static readonly Vector4 ButtonLabelMargin = new(8f, 2f, 8f, 2f);
        private const float ButtonLabelMinFontSize = 10f;

        // 일괄 적용 대상으로 보는 기존 배경 - 비어 있거나 단색(SolidWhite)·Unity 기본 버튼 모양. 그 밖의 스프라이트는 아이콘 버튼이라 건드리지 않는다.
        private const string SolidSpriteName = "SolidWhite";
        private const string BuiltinButtonSpriteName = "UISprite";

        public static void ApplyPanelFrame(Image image) => ApplyFrame(image, UIArtAssets.LoadFrame(UIArtAssets.PanelFrame), PanelBorderScale);

        /// <summary>
        /// 버튼 배경을 프레임으로 바꾸고 하위 글자를 양피지용 색·안쪽 여백으로 맞춘다. singleLine은 좁은 상시 버튼(방향성 지시 등)이 여백 때문에
        /// 두 줄로 꺾이지 않게 할 때만 - 선택지처럼 여러 줄이 정상인 버튼에는 쓰지 않는다. skipUnder 아래 글자(툴팁 등)는 색을 바꾸지 않는다.
        /// </summary>
        public static void ApplyButtonFrame(Image image, bool singleLine, Transform skipUnder = null)
        {
            if (image == null) return;
            ApplyFrame(image, UIArtAssets.LoadFrame(UIArtAssets.ButtonFrame), ButtonBorderScale);

            foreach (var text in image.GetComponentsInChildren<TMP_Text>(true))
            {
                if (skipUnder != null && text.transform.IsChildOf(skipUnder)) continue;
                text.color = UIArtAssets.TextOnParchment;
                text.margin = ButtonLabelMargin;
                if (!singleLine) continue;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                if (text.enableAutoSizing) text.fontSizeMin = Mathf.Min(text.fontSizeMin, ButtonLabelMinFontSize);
            }
        }

        /// <summary>
        /// root 아래 글자 버튼 전체에 버튼 프레임을 입힌다(비활성 템플릿 포함). 제외: 배경 Image가 없거나 거의 투명한 버튼(클릭 영역),
        /// 아이콘 스프라이트를 쓰는 버튼, 글자가 없는 버튼. 재실행 시 이미 프레임이 입혀진 버튼도 다시 대상이 된다(결과 동일).
        /// </summary>
        public static int ApplyButtonFramesUnder(Transform root) => ApplyButtonFramesUnder(root, null);

        /// <param name="skip">참이면 건너뛸 버튼(디버그 버튼 등, 기획 131 §2).</param>
        public static int ApplyButtonFramesUnder(Transform root, System.Func<Button, bool> skip)
        {
            if (root == null) return 0;
            var count = 0;
            var frame = UIArtAssets.LoadFrame(UIArtAssets.ButtonFrame);
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                if (skip != null && skip(button)) continue;
                var image = button.GetComponent<Image>();
                if (image == null || image.color.a < 0.1f) continue;
                if (image.sprite != null && image.sprite != frame && image.sprite.name != SolidSpriteName && image.sprite.name != BuiltinButtonSpriteName) continue;
                if (button.GetComponentInChildren<TMP_Text>(true) == null) continue;
                ApplyButtonFrame(image, singleLine: false);
                count++;
            }
            return count;
        }

        /// <summary>임의 프레임(기획 118번 등)을 9-slice로 입힌다. borderScale이 클수록 테두리가 얇게 그려진다.</summary>
        public static void ApplySlicedFrame(Image image, string frameName, float borderScale) => ApplyFrame(image, UIArtAssets.LoadFrame(frameName), borderScale);

        /// <summary>채움형(Filled) 게이지 - 채움 방식·fillAmount는 런타임이 정하므로 스프라이트·색만 바꾼다.</summary>
        public static void ApplyFillSprite(Image image, string frameName)
        {
            var sprite = UIArtAssets.LoadFrame(frameName);
            if (image == null || sprite == null) return;
            image.sprite = sprite;
            image.color = Color.white;
        }

        /// <summary>
        /// panel이 바로 감싸는 글자만 색을 바꾼다(가장 가까운 상위 Image가 panel인 글자) - 패널 안 버튼·아이템 블록처럼 자기 바탕을 가진
        /// 요소의 글자는 그 바탕 기준 색을 유지해야 하기 때문.
        /// </summary>
        public static void RecolorOwnTexts(Image panel, Color color)
        {
            if (panel == null) return;
            foreach (var text in panel.GetComponentsInChildren<TMP_Text>(true))
            {
                var owner = text.transform.parent != null ? text.transform.parent.GetComponentInParent<Image>(true) : null;
                if (owner == panel) text.color = color;
            }
        }

        // 칸 테두리(기획 131 §3 - 인벤토리 칸에 정비창 배치 칸 그림 재사용). 칸 색(빈 칸·아이템 모양 강조)은 런타임이 Image.color로 곱하므로 색은 두지 않는다.
        private const float CellBorderScale = 2f;
        // 게이지 틀 9-slice 기본 배율(Field 진행 게이지와 같은 값). 틀 테두리 저장본 24/16px(좌우/상하, UIArtAssets.FrameBorder).
        private const float GaugeBorderScale = 1.5f;
        private const float GaugeFrameBorderX = 24f;
        private const float GaugeFrameBorderY = 16f;
        // 얇은 게이지(로딩 바 약 18px)에서 테두리가 높이를 다 덮지 않게, 위아래 테두리를 합쳐 높이의 이 비율 이하로 줄인다(2026-11-30 캡처 - 채움이 2px로 보임).
        private const float GaugeMaxBorderRatio = 0.5f;

        public static void ApplyCellFrame(Image image)
        {
            var sprite = UIArtAssets.LoadFrame(UIArtAssets.FormationSlot);
            if (image == null || sprite == null) return;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.pixelsPerUnitMultiplier = CellBorderScale;
        }

        /// <summary>
        /// 채움 영역(FillArea) 구조 게이지 - 채움이 가로 앵커 끝(anchorMax.x)으로 진행률을 나타내는 게이지(숙소 휴식 진행·로딩 바, 설계 132 §2).
        /// 여백은 채움 영역에 준다 - 채움 자체에 주면 진행 초반에 폭이 음수가 된다.
        /// </summary>
        public static void ApplyAnchoredGauge(Image gauge, RectTransform fillArea, Image fill)
        {
            // 테두리 두께(=채움 여백)를 게이지 높이에 맞춘다 - 높이를 모르면(레이아웃 미계산) 기본 배율.
            var height = gauge != null ? gauge.rectTransform.rect.height : 0f;
            var scale = height > 0f ? Mathf.Max(GaugeBorderScale, GaugeFrameBorderY * 2f / (height * GaugeMaxBorderRatio)) : GaugeBorderScale;
            ApplySlicedFrame(gauge, UIArtAssets.GaugeFrame, scale);
            ApplyFillSprite(fill, UIArtAssets.GaugeFill);
            if (fillArea == null) return;
            var inset = new Vector2(GaugeFrameBorderX, GaugeFrameBorderY) / scale;
            fillArea.offsetMin = inset;
            fillArea.offsetMax = -inset;
        }

        /// <summary>Image Tiled에서 그림 한 장(축 방향 spritePixels 픽셀)이 화면에서 screenSize 크기로 그려지게 하는 배율 - 계산은 UITiledScale.</summary>
        public static float TiledMultiplier(Sprite sprite, float spritePixels, float screenSize)
            => UITiledScale.Multiplier(spritePixels, sprite.pixelsPerUnit, screenSize);

        public static void ApplyIcon(Image image, string iconName)
        {
            var sprite = UIArtAssets.LoadIcon(iconName);
            if (image == null || sprite == null) return;
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.color = Color.white;
        }

        private static void ApplyFrame(Image image, Sprite sprite, float borderScale)
        {
            if (image == null || sprite == null) return;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.pixelsPerUnitMultiplier = borderScale;
            image.color = Color.white;
        }
    }
}
