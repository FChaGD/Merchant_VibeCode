using System.Collections.Generic;
using Game.Core;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    // 유닛이 지나간 자국의 기록·복원 규칙(Docs/설계/168번 §5).
    public class BattleGrassTrailTests
    {
        private const float Step = 1f / 60f;
        private const int CellsPerSide = 32;
        private CpuBattleGrassTrailMap map;

        [SetUp]
        public void SetUp()
        {
            map = new CpuBattleGrassTrailMap();
            map.Reset(new Vector2(-4f, -4f), 8f, 0.5f, 1.5f);
        }

        [TearDown]
        public void TearDown() => map.Dispose();

        private void Run(float seconds, params GrassPusher[] pushers)
        {
            for (var i = 0; i < Mathf.RoundToInt(seconds / Step); i++) map.Advance(pushers, Step);
        }

        private Vector2 At(float x, float y)
        {
            var data = ((Texture2D)map.Texture).GetPixelData<sbyte>(0);
            var i = (Mathf.FloorToInt((y + 4f) / 0.25f) * CellsPerSide + Mathf.FloorToInt((x + 4f) / 0.25f)) * 4;
            var value = new Vector2(data[i], data[i + 1]) / 127f;
            Assert.AreEqual(value.magnitude, data[i + 2] / 127f, 0.01f, "B 채널은 눌린 세기");
            return value;
        }

        private static GrassPusher Foot(float x, float y) => new(new Vector2(x, y), 0f);

        [Test]
        public void Grass_LeansAwayFromFoot_WeakerTowardEdge()
        {
            Run(0.5f, Foot(0f, 0f));
            Assert.Greater(At(0.1f, 0.1f).x, 0f);
            Assert.Less(At(-0.1f, 0.1f).x, 0f);
            Assert.Less(At(0.1f, -0.1f).y, 0f);
            Assert.Greater(At(0.1f, 0.1f).magnitude, At(0.3f, 0.1f).magnitude);
            Assert.AreEqual(Vector2.zero, At(0.8f, 0.1f), "반경 밖은 정확히 0");
        }

        [Test]
        public void Body_PressesFullyInside_AndReachesPastEdge()
        {
            Run(0.5f, new GrassPusher(Vector2.zero, 1f));
            Assert.AreEqual(1f, At(0.6f, 0.1f).magnitude, 0.02f);
            Assert.Greater(At(1.1f, 0.1f).x, 0f);
        }

        [Test]
        public void StrongerPusherWins_RegardlessOfOrder()
        {
            Run(0.5f, Foot(0f, 0.125f), Foot(0.6f, 0.125f));
            var first = At(0.1f, 0.1f);
            map.Reset(new Vector2(-4f, -4f), 8f, 0.5f, 1.5f);
            Run(0.5f, Foot(0.6f, 0.125f), Foot(0f, 0.125f));
            Assert.Greater(first.x, 0f, "가까운 왼쪽 발이 오른쪽으로 민다");
            Assert.AreEqual(first, At(0.1f, 0.1f));
        }

        [Test]
        public void WeakerPusher_DoesNotOverwriteFreshTrail()
        {
            Run(0.5f, Foot(0f, 0.125f));
            Run(Step, Foot(0.55f, 0.125f));
            Assert.Greater(At(0.1f, 0.1f).x, 0.5f);
        }

        [Test]
        public void Trail_FadesOverRecoverTime_ThenLeavesActiveList()
        {
            Run(0.5f, Foot(0f, 0f));
            var pressed = At(0.1f, 0.1f).magnitude;
            Run(0.75f);
            Assert.AreEqual(pressed - 0.5f, At(0.1f, 0.1f).magnitude, 0.03f);
            Assert.Greater(map.ActiveCellCount, 0);
            Run(0.8f);
            Assert.AreEqual(Vector2.zero, At(0.1f, 0.1f));
            Assert.AreEqual(0, map.ActiveCellCount);
        }

        // 발이 지나가면 눕는 방향이 반대로 바뀐다 - 한 프레임에 튀지 않아야 한다.
        [Test]
        public void PassingFoot_TurnsGrassGradually()
        {
            var previous = At(0.1f, 0.1f);
            for (var x = -1f; x < 1f; x += Step * 2f)
            {
                map.Advance(new[] { Foot(x, 0.1f) }, Step);
                var now = At(0.1f, 0.1f);
                Assert.Less((now - previous).magnitude, 0.2f);
                previous = now;
            }
        }

        // 눕는 방향이 반대로 바뀔 때 세기가 0을 지나면 걸어온 길에 자국이 남지 않는다.
        [Test]
        public void WalkingPast_LeavesStrongTrail()
        {
            for (var x = -1f; x < 0.9f; x += Step * 2f) map.Advance(new[] { Foot(x, 0.125f) }, Step);
            Assert.Greater(At(0.1f, 0.1f).magnitude, 0.6f);
        }

        // 발이 칸 중심과 같은 높이로 지나가면 눕는 방향이 정확히 180도 바뀐다 - 회전 축을 못 정해 멈추면 안 된다.
        [Test]
        public void ExactlyOppositePush_StillTurnsGrass()
        {
            Run(0.5f, Foot(0f, 0.125f));
            Assert.Greater(At(0.1f, 0.1f).x, 0.5f);
            Run(1f, Foot(0.25f, 0.125f));
            Assert.Less(At(0.1f, 0.1f).x, -0.5f);
        }

        [Test]
        public void OutsideOrAtFieldEdge_DoesNotThrow()
        {
            Run(0.1f, Foot(100f, 100f), Foot(-4f, -4f), Foot(4f, 4f), Foot(-100f, 0f));
            Assert.Greater(At(-3.9f, -3.9f).magnitude, 0f);
        }

        [Test]
        public void PausedTime_ChangesNothing()
        {
            Run(0.5f, Foot(0f, 0f));
            var before = At(0.1f, 0.1f);
            map.Advance(new List<GrassPusher>(), 0f);
            Assert.AreEqual(before, At(0.1f, 0.1f));
        }

        [TestCase(8f)]
        [TestCase(12f)]
        public void Reset_ClearsTrail(float nextFieldSize)
        {
            Run(0.5f, Foot(0f, 0f));
            map.Reset(new Vector2(-4f, -4f), nextFieldSize, 0.5f, 1.5f);
            Assert.AreEqual(0, map.ActiveCellCount);
            foreach (var value in ((Texture2D)map.Texture).GetPixelData<sbyte>(0)) Assert.AreEqual(0, value);
        }

        // 그래픽카드 방식(Docs/설계/172번 §7)은 셰이더라 규칙을 따로 적어 두었다 - 같은 움직임에서 CPU 방식과 같은 자국이 나와야 한다.
        [Test]
        public void GpuMap_MatchesCpuMap([Values(1, 2, 3)] int seed)
        {
            var shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/BattleGrassTrail.shader");
            Assert.IsNotNull(shader);
            if (!GpuBattleGrassTrailMap.IsSupported(shader)) Assert.Ignore("이 장치는 그래픽카드 방식을 쓰지 않는다.");
            var random = new System.Random(seed);
            var gpu = new GpuBattleGrassTrailMap(shader);
            var pushers = new List<GrassPusher> { new(new Vector2(1.5f, 1f), 0.6f) };
            for (var i = 0; i < 12; i++) pushers.Add(Foot((float)random.NextDouble() * 9f - 4.5f, (float)random.NextDouble() * 9f - 4.5f));
            var headings = new float[pushers.Count];
            try
            {
                gpu.Reset(new Vector2(-4f, -4f), 8f, 0.5f, 1.5f);
                var pressed = 0;
                for (var step = 0; step < 240; step++)
                {
                    for (var i = 1; i < pushers.Count; i++)
                    {
                        headings[i] += ((float)random.NextDouble() - 0.5f) * 0.6f;
                        pushers[i] = Foot(pushers[i].Position.x + Mathf.Cos(headings[i]) * 0.04f, pushers[i].Position.y + Mathf.Sin(headings[i]) * 0.04f);
                    }
                    map.Advance(pushers, Step);
                    gpu.Advance(pushers, Step);
                    if (step % 40 == 39) pressed += CountPressed_AssertSame(gpu, step);
                }
                Assert.Greater(pressed, 300, "자국이 충분히 있어야 의미 있는 비교다");
            }
            finally
            {
                gpu.Dispose();
            }
        }

        private int CountPressed_AssertSame(GpuBattleGrassTrailMap gpu, int step)
        {
            var read = new Texture2D(CellsPerSide, CellsPerSide, TextureFormat.RGBAFloat, false);
            RenderTexture.active = (RenderTexture)gpu.Texture;
            read.ReadPixels(new Rect(0, 0, CellsPerSide, CellsPerSide), 0, 0);
            RenderTexture.active = null;
            var actual = read.GetPixelData<Vector4>(0);
            var expected = ((Texture2D)map.Texture).GetPixelData<sbyte>(0);
            var pressed = 0;
            for (var i = 0; i < actual.Length; i++)
            {
                for (var channel = 0; channel < 3; channel++)
                    Assert.AreEqual(expected[i * 4 + channel] / 127f, actual[i][channel], 0.02f, $"{step}번째, 칸 {i % CellsPerSide},{i / CellsPerSide}, 채널 {channel}");
                if (expected[i * 4 + 2] > 0) pressed++;
            }
            Object.DestroyImmediate(read);
            return pressed;
        }
    }
}
