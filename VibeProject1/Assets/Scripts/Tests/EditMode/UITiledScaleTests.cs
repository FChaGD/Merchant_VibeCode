using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>
    /// Image Tiled 반복 단위 배율(설계 134 §5.2·§5.3) - 상행 지도 도로 띠·양피지 바탕 크기가 이 계산 하나에 달려 있다.
    /// </summary>
    public class UITiledScaleTests
    {
        private const float Tolerance = 1e-3f;

        [Test]
        public void Multiplier_RoadStrip_107pxTo20px()
        {
            // 도로 띠: 높이 107px·PPU 256 그림을 굵기 20px로.
            Assert.AreEqual(2.090f, UITiledScale.Multiplier(107f, 256f, 20f), Tolerance);
        }

        [Test]
        public void Multiplier_Parchment_1024pxTo512px()
        {
            // 지도 바탕: 1024px·PPU 256 그림 한 장을 512px로.
            Assert.AreEqual(0.78125f, UITiledScale.Multiplier(1024f, 256f, 512f), Tolerance);
        }

        [Test]
        public void Multiplier_ScreenSizeEqualsNativeSize_IsOne()
        {
            // PPU가 캔버스 기준값(100)과 같으면 그림 픽셀 그대로의 크기에서 배율 1.
            Assert.AreEqual(1f, UITiledScale.Multiplier(64f, UITiledScale.CanvasReferencePixelsPerUnit, 64f), Tolerance);
        }
    }
}
