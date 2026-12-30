using System.Linq;
using Game.Core;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    // 구름 그림자의 무늬와 판정(Docs/설계/169번 §3).
    public class BattleCloudTests
    {
        private static readonly byte[] Ranks = BattleCloudMap.Build(1);
        private BattleCloudShadow clouds;
        private Material floor;
        private Material grass;

        [SetUp]
        public void SetUp()
        {
            clouds = new BattleCloudShadow();
            floor = new Material(Shader.Find("Game/BattleFloorSplat"));
            grass = new Material(Shader.Find("Game/BattleGrass"));
        }

        [TearDown]
        public void TearDown()
        {
            BattleCloudLibrary.Release();
            Object.DestroyImmediate(floor);
            Object.DestroyImmediate(grass);
        }

        private static BattleCloudSettings Settings(float cover = 0.3f, float shade = 0.2f, float midWidth = 0.1f, float speed = 1.5f)
        {
            var settings = new BattleCloudSettings();
            Set(settings, "size", 12f);
            Set(settings, "cover", cover);
            Set(settings, "shade", shade);
            Set(settings, "midWidth", midWidth);
            Set(settings, "speed", speed);
            return settings;
        }

        private static void Set(object target, string name, object value)
            => target.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(target, value);

        [TestCase(0.1f)]
        [TestCase(0.3f)]
        [TestCase(0.6f)]
        public void Threshold_EqualsCoveredShare(float cover)
            => Assert.AreEqual(cover, Ranks.Count(rank => rank / 255f < cover) / (float)Ranks.Length, 0.01f);

        [Test]
        public void Pattern_WrapsWithoutSeam()
        {
            // 가장자리를 넘는 이웃 차이가 안쪽 이웃 차이보다 크면 이음매가 보인다.
            const int N = BattleCloudMap.Size;
            var inside = 0;
            var seam = 0;
            for (var y = 0; y < N; y++)
            {
                for (var x = 0; x < N - 1; x++) inside = Mathf.Max(inside, Mathf.Abs(Ranks[y * N + x] - Ranks[y * N + x + 1]));
                seam = Mathf.Max(seam, Mathf.Abs(Ranks[y * N] - Ranks[y * N + N - 1]), Mathf.Abs(Ranks[y] - Ranks[(N - 1) * N + y]));
            }
            Assert.LessOrEqual(seam, inside);
            Assert.AreEqual(BattleCloudMap.Sample(Ranks, new Vector2(0.3f, 0.25f)), BattleCloudMap.Sample(Ranks, new Vector2(3.3f, -0.75f)), 1e-3f);
        }

        [Test]
        public void Shade_HasThreeSteps_AndTwoWithoutMid()
        {
            float[] Steps() => Enumerable.Range(0, 4000).Select(i => clouds.ShadeAt(new Vector2(i % 80, i / 80f))).Distinct().OrderBy(v => v).ToArray();
            clouds.Configure(Settings(), null, Vector2.right, Vector2.zero, floor, grass);
            Assert.AreEqual(new[] { 0f, 0.1f, 0.2f }, Steps());
            clouds.Configure(Settings(midWidth: 0f), null, Vector2.right, Vector2.zero, floor, grass);
            Assert.AreEqual(new[] { 0f, 0.2f }, Steps());
        }

        [Test]
        public void Clouds_MoveAlongWind_AndStopWithTime()
        {
            clouds.Configure(Settings(), null, Vector2.right, Vector2.zero, floor, grass);
            var before = Enumerable.Range(0, 200).Select(i => clouds.ShadeAt(new Vector2(i * 0.4f, 5f))).ToArray();
            clouds.Advance(0f);
            Assert.AreEqual(before, Enumerable.Range(0, 200).Select(i => clouds.ShadeAt(new Vector2(i * 0.4f, 5f))).ToArray());
            clouds.Advance(4f); // 초당 1.5m로 6m
            var moved = Enumerable.Range(0, 200).Count(i => clouds.ShadeAt(new Vector2(i * 0.4f + 6f, 5f)) == before[i]);
            Assert.Greater(moved, 195);
        }

        [Test]
        public void Materials_GetSameCloud_AndNoneWhenOff()
        {
            clouds.Configure(Settings(), null, Vector2.right, Vector2.zero, floor, grass);
            clouds.Advance(1f);
            Assert.AreEqual(floor.GetVector("_Cloud"), grass.GetVector("_Cloud"));
            Assert.AreEqual(floor.GetVector("_CloudOffset"), grass.GetVector("_CloudOffset"));
            Assert.AreSame(floor.GetTexture("_CloudMap"), grass.GetTexture("_CloudMap"));
            clouds.Configure(null, null, Vector2.zero, Vector2.zero, floor, null);
            Assert.AreEqual(0f, floor.GetVector("_Cloud").y);
            Assert.AreEqual(0f, clouds.ShadeAt(Vector2.zero));
        }

        [Test]
        public void Library_SheetsDiffer_AndBuildOnlyRequested()
        {
            BattleCloudLibrary.Release();
            BattleCloudLibrary.Texture(2);
            Assert.AreEqual(new[] { false, false, true, false }, Enumerable.Range(0, BattleCloudLibrary.Count).Select(BattleCloudLibrary.IsReady).ToArray());
            Assert.AreSame(BattleCloudLibrary.Texture(2), BattleCloudLibrary.Texture(2));
            for (var i = 0; i < BattleCloudLibrary.Count; i++)
            {
                Assert.AreEqual(0.3f, BattleCloudLibrary.Ranks(i).Count(rank => rank / 255f < 0.3f) / (float)BattleCloudLibrary.Ranks(i).Length, 0.01f);
                for (var j = 0; j < i; j++) CollectionAssert.AreNotEqual(BattleCloudLibrary.Ranks(i), BattleCloudLibrary.Ranks(j));
            }
        }

        // 무늬를 돌려도 구름은 바람 방향으로 흘러야 한다.
        [Test]
        public void Orientation_KeepsWindDirection()
        {
            var seen = new System.Collections.Generic.HashSet<float>();
            for (var orientation = 0; orientation < 8; orientation++)
            {
                clouds.Configure(Settings(), null, Vector2.right, Vector2.zero, floor, grass);
                Set(clouds, "orientation", orientation);
                Set(clouds, "velocity", (Vector2)clouds.GetType().GetMethod("ToPattern", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(clouds, new object[] { Vector2.right }) * (1.5f / 96f));
                Set(clouds, "travelled", Vector2.zero);
                var before = Enumerable.Range(0, 200).Select(i => clouds.ShadeAt(new Vector2(i * 0.4f, 5f))).ToArray();
                clouds.Advance(4f);
                Assert.Greater(Enumerable.Range(0, 200).Count(i => clouds.ShadeAt(new Vector2(i * 0.4f + 6f, 5f)) == before[i]), 195, "회전 " + orientation);
                seen.Add(before.Select((v, i) => v * (i + 1)).Sum());
            }
            Assert.AreEqual(8, seen.Count, "8가지가 서로 다른 모습이어야 한다");
        }

        private static BattleFloorLayout Layout(int seed) => new(null, new BattleFloorMap(4, new byte[25], new byte[25], seed), null, seed % 5, seed % 3, 4);

        // 셰이더(BattleFloorCommon.hlsl CloudUv)와 같은 식에 재질 값을 넣어 읽은 그늘이 유닛 판정과 같아야 한다 - 어긋나면 바닥 그늘과 유닛 그늘이 따로 논다.
        [Test]
        public void MaterialValues_MatchUnitShade_InEveryOrientation()
        {
            var fieldMin = new Vector2(-8f, -6f);
            var seen = new System.Collections.Generic.HashSet<Vector4>();
            for (var seed = 0; seed < 64; seed++)
            {
                clouds.Configure(Settings(), Layout(seed), new Vector2(0.6f, 0.8f), fieldMin, floor, grass);
                clouds.Advance(3f);
                var cloud = floor.GetVector("_Cloud");
                var axis = floor.GetVector("_CloudAxis");
                var offset = floor.GetVector("_CloudOffset");
                Assert.AreEqual(axis, grass.GetVector("_CloudAxis"));
                seen.Add(axis);

                var sheet = Enumerable.Range(0, BattleCloudLibrary.Count).Single(i => BattleCloudLibrary.IsReady(i) && BattleCloudLibrary.Texture(i) == floor.GetTexture("_CloudMap"));
                var same = 0;
                for (var i = 0; i < 200; i++)
                {
                    var world = new Vector2(i % 20 * 1.3f, i / 20 * 1.7f) + fieldMin;
                    var p = (world - fieldMin) / BattleFloorGeometry.TileSize * cloud.x;
                    var uv = new Vector2(p.x * axis.x + p.y * axis.y, p.x * axis.z + p.y * axis.w) + (Vector2)offset;
                    var value = BattleCloudMap.Sample(BattleCloudLibrary.Ranks(sheet), uv);
                    var expected = value < cloud.z ? cloud.y : value < cloud.w ? cloud.y * 0.5f : 0f;
                    if (Mathf.Abs(expected - clouds.ShadeAt(world)) < 1e-4f) same++;
                }
                Assert.GreaterOrEqual(same, 199, "시드 " + seed); // 문턱에 걸친 점 하나는 반올림으로 갈릴 수 있다
            }
            Assert.AreEqual(8, seen.Count, "8가지 회전이 모두 나와야 한다");
        }

        [Test]
        public void SameLayout_KeepsSheetAndOrientation()
        {
            var other = new BattleCloudShadow();
            for (var seed = 0; seed < 8; seed++)
            {
                clouds.Configure(Settings(), Layout(seed), Vector2.right, Vector2.zero, floor, null);
                other.Configure(Settings(), Layout(seed), Vector2.right, Vector2.zero, grass, null);
                Assert.AreSame(floor.GetTexture("_CloudMap"), grass.GetTexture("_CloudMap"));
                Assert.AreEqual(floor.GetVector("_CloudAxis"), grass.GetVector("_CloudAxis"));
                Assert.AreEqual(floor.GetVector("_CloudOffset"), grass.GetVector("_CloudOffset"));
            }
        }

        [Test]
        public void StartOffset_SameLayoutSamePlace()
        {
            Assert.AreEqual(BattleCloudShadow.StartOffset(5, 2, 3), BattleCloudShadow.StartOffset(5, 2, 3));
            Assert.AreNotEqual(BattleCloudShadow.StartOffset(5, 2, 3), BattleCloudShadow.StartOffset(6, 2, 3));
        }
    }
}
