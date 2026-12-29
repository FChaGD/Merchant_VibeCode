using Game.Core;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    // 전투 바닥 배치 맵 생성·선택·스플랫 변환 규칙(Docs/설계/120번 §4.1·§5, 121번 §4).
    public class BattleFloorMapTests
    {
        private static BattleFloorGenerationSettings DefaultSettings(float dirtRatio = 0.15f)
            => new(3, dirtRatio, 6f, 2f, 0.3f);

        [Test]
        public void MaxTilesPerAxis_CoversLargestFormationSpawnSquare()
        {
            // 50×50 대열: 반폭 24.5 → 대각 약 34.65 + 스폰 여유 10 = 44.65m → ⌈89.3 / 2⌉ = 45칸.
            Assert.AreEqual(45, BattleFloorGeometry.MaxTilesPerAxis);
        }

        [TestCase(null, 3)]
        [TestCase(0f, 3)]
        [TestCase(29f, 3)]
        [TestCase(90f, 6)]
        [TestCase(100f, 6)]
        [TestCase(160f, 8)]
        public void MapCountFor_FollowsFormula(float? seconds, int expected)
        {
            Assert.AreEqual(expected, BattleFloorGeometry.MapCountFor(seconds));
        }

        [Test]
        public void Generate_VertexRatiosFollowSettings()
        {
            var dirt = 0; var total = 0;
            for (var seed = 0; seed < 4; seed++)
            {
                var map = BattleFloorMapGenerator.Generate(45, DefaultSettings(), new System.Random(seed));
                ForEachVertex(map, (x, y) =>
                {
                    total++;
                    if (map.IsDirt(x, y)) dirt++;
                });
            }
            Assert.AreEqual(0.15f, dirt / (float)total, 0.03f);
        }

        [Test]
        public void Generate_ZeroDirtRatio_HasNoDirt()
        {
            var map = BattleFloorMapGenerator.Generate(20, DefaultSettings(0f), new System.Random(3));
            ForEachVertex(map, (x, y) => Assert.IsFalse(map.IsDirt(x, y)));
        }

        [Test]
        public void Generate_NoDirtSprites_HasNoDirt()
        {
            var map = BattleFloorMapGenerator.Generate(20, new BattleFloorGenerationSettings(0, 0.15f, 6f, 2f, 0.3f), new System.Random(3));
            ForEachVertex(map, (x, y) => Assert.IsFalse(map.IsDirt(x, y)));
        }

        [Test]
        public void Generate_SameSeedIsDeterministic()
        {
            var a = BattleFloorMapGenerator.Generate(30, DefaultSettings(), new System.Random(9));
            var b = BattleFloorMapGenerator.Generate(30, DefaultSettings(), new System.Random(9));
            Assert.AreEqual(a.Seed, b.Seed);
            CollectionAssert.AreEqual(BattleFloorSplat.ToPixels(a), BattleFloorSplat.ToPixels(b));
        }

        [Test]
        public void Splat_PixelsMatchVerticesRowZeroIsBottom()
        {
            var flags = new byte[3 * 3];
            flags[0] = BattleFloorMap.DirtBit;                                   // (0,0) 왼쪽 아래
            flags[1 * 3 + 2] = BattleFloorMap.DirtBit;                           // (2,1)
            var pixels = BattleFloorSplat.ToPixels(new BattleFloorMap(2, flags, 0));
            Assert.AreEqual(9, pixels.Length);
            Assert.AreEqual(new Color32(0, 0, 255, 255), pixels[0]);
            Assert.AreEqual(new Color32(0, 0, 255, 255), pixels[1 * 3 + 2]);
            Assert.AreEqual(new Color32(0, 0, 0, 255), pixels[2 * 3 + 2]);
        }

        [Test]
        public void Picker_UsesUnusedMapsFirstThenRandomWithinRange()
        {
            var picker = new BattleFloorMapPicker(3, new System.Random(1));
            var first = new[] { picker.NextMapIndex(), picker.NextMapIndex(), picker.NextMapIndex() };
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, first);
            for (var i = 0; i < 50; i++) Assert.That(picker.NextMapIndex(), Is.InRange(0, 2));
        }

        [Test]
        public void Picker_CropOriginKeepsRangeInsideMap()
        {
            var picker = new BattleFloorMapPicker(1, new System.Random(4));
            for (var i = 0; i < 200; i++) Assert.That(picker.NextCropOrigin(45, 30), Is.InRange(0, 15));
            Assert.AreEqual(0, picker.NextCropOrigin(45, 45));
            Assert.AreEqual(0, picker.NextCropOrigin(45, 60));
        }

        private static void ForEachVertex(BattleFloorMap map, System.Action<int, int> visit)
        {
            for (var y = 0; y < map.VertexCount; y++)
                for (var x = 0; x < map.VertexCount; x++)
                    visit(x, y);
        }
    }
}
