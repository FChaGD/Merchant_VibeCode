namespace Game.Core
{
    /// <summary>
    /// Image Tiled에서 그림 한 장이 화면에서 원하는 크기로 반복되게 하는 pixelsPerUnitMultiplier 계산(설계 134 §5). 에디터 아트 적용(UIArtSkin)이
    /// 쓰지만 순수 계산이라 테스트할 수 있게 런타임 어셈블리에 둔다. Tiled 한 장의 화면 크기 = 그림 픽셀 ÷ (스프라이트 PPU ÷ 캔버스 기준 PPU × 배율).
    /// </summary>
    public static class UITiledScale
    {
        // 모든 씬 CanvasScaler의 Reference Pixels Per Unit(기본값 100, 2026-12-02 씬 5개 확인). 바꾸면 반복 그림 크기가 함께 어긋나므로 여기 한 곳만 고친다.
        public const float CanvasReferencePixelsPerUnit = 100f;

        /// <param name="spritePixels">반복 축 방향 그림 픽셀 수(가로 반복 띠면 높이, 바탕이면 폭).</param>
        /// <param name="spritePixelsPerUnit">스프라이트 PPU.</param>
        /// <param name="screenSize">그 축에서 한 장이 화면에 그려질 크기(px).</param>
        public static float Multiplier(float spritePixels, float spritePixelsPerUnit, float screenSize)
            => spritePixels / spritePixelsPerUnit * CanvasReferencePixelsPerUnit / screenSize;
    }
}
