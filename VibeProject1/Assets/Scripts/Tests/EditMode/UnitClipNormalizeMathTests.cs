using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>설계 129 §5.5 - 종류별 프레임 규격 통일 계산(가장 낮은 밀도로 축소, 기준점 정렬 캔버스, 이미 통일이면 무변경).</summary>
    public class UnitClipNormalizeMathTests
    {
        private static UnitClipNormalizeMath.Frame F(int w, int h, float px, float py, float ppu) => new(new Vector2Int(w, h), new Vector2(px, py), ppu);

        [Test]
        public void TargetPpu_IsLowest_AndHigherIsScaledDown()
        {
            // 검사 대기(434×422, 363)·걷기(474×480, 420)
            var plan = UnitClipNormalizeMath.Build(new[] { F(434, 422, 0.5f, 0.5f, 363f), F(474, 480, 0.5f, 0.5f, 420f) });
            Assert.AreEqual(363f, plan.TargetPpu);
            Assert.AreEqual(new Vector2Int(434, 422), plan.Placements[0].ScaledSize, "목표 밀도 클립은 그대로");
            Assert.AreEqual(new Vector2Int(Mathf.RoundToInt(474 * 363f / 420f), Mathf.RoundToInt(480 * 363f / 420f)), plan.Placements[1].ScaledSize, "0.864배 축소");
            Assert.IsFalse(plan.AlreadyUniform);
        }

        [Test]
        public void Canvas_AlignsPivotPixel()
        {
            // A: 100×100 기준점 (20, 50) / B: 60×80 기준점 (45, 10)
            var plan = UnitClipNormalizeMath.Build(new[] { F(100, 100, 0.2f, 0.5f, 100f), F(60, 80, 0.75f, 0.125f, 100f) });
            // 왼쪽 최대 45, 오른쪽 최대 80, 아래 최대 50, 위 최대 70
            Assert.AreEqual(new Vector2Int(125, 120), plan.Canvas);
            Assert.AreEqual(45f / 125f, plan.Pivot01.x, 1e-6f);
            Assert.AreEqual(50f / 120f, plan.Pivot01.y, 1e-6f);
            Assert.AreEqual(new Vector2Int(25, 0), plan.Placements[0].Offset);
            Assert.AreEqual(new Vector2Int(0, 40), plan.Placements[1].Offset);
            // 놓인 뒤 두 프레임의 기준점 픽셀이 같다
            Assert.AreEqual(plan.Placements[0].Offset + new Vector2Int(20, 50), plan.Placements[1].Offset + new Vector2Int(45, 10));
        }

        [Test]
        public void AlreadyUniform_WhenSizePpuPivotMatch()
        {
            var plan = UnitClipNormalizeMath.Build(new[] { F(200, 150, 0.4f, 0.6f, 300f), F(200, 150, 0.40001f, 0.6f, 300f) });
            Assert.IsTrue(plan.AlreadyUniform);
            Assert.AreEqual(new Vector2Int(200, 150), plan.Canvas);
        }

        [Test]
        public void Normalized_Result_IsUniform_OnRerun()
        {
            var first = UnitClipNormalizeMath.Build(new[] { F(434, 422, 0.577f, 0.537f, 363f), F(474, 480, 0.575f, 0.552f, 420f), F(896, 452, 0.516f, 0.499f, 315f) });
            var frame = F(first.Canvas.x, first.Canvas.y, first.Pivot01.x, first.Pivot01.y, first.TargetPpu);
            var second = UnitClipNormalizeMath.Build(new[] { frame, frame, frame });
            Assert.IsTrue(second.AlreadyUniform, "통일 결과를 다시 넣으면 변경 없음");
            Assert.AreEqual(first.Canvas, second.Canvas);
        }

        [Test]
        public void Downscale_AveragesArea_AndKeepsTransparentEdgeColor()
        {
            // 2×1 → 1×1: 불투명 빨강 + 완전 투명 검정 → 빨강, 알파 절반(검은 번짐 없음)
            var src = new[] { new Color32(255, 0, 0, 255), new Color32(0, 0, 0, 0) };
            var dst = UnitClipNormalizeMath.Downscale(src, 2, 1, 1, 1);
            Assert.AreEqual(255, dst[0].r);
            Assert.AreEqual(128, dst[0].a, 1);
        }

        [Test]
        public void Place_PutsPixelAtOffset()
        {
            var scaled = new[] { new Color32(1, 2, 3, 255) };
            var dst = UnitClipNormalizeMath.Place(scaled, Vector2Int.one, new Vector2Int(3, 2), new Vector2Int(2, 1));
            Assert.AreEqual(255, dst[1 * 3 + 2].a);
            Assert.AreEqual(0, dst[0].a);
        }
    }
}
