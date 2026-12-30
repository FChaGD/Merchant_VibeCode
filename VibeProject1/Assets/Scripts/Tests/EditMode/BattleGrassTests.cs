using System.Linq;
using Game.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Text.RegularExpressions;

namespace Game.Core.Tests
{
    // 풀 가로줄 배치와 발 기준 앞뒤 순서(Docs/설계/165번 §4·§5).
    public class BattleGrassTests
    {
        private GameObject go;
        private BattleGrassSet set;
        private Texture2DArray clumps;
        private Material material;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Grass");
            clumps = new Texture2DArray(4, 2, 3, TextureFormat.RGBA32, false);
            material = new Material(Shader.Find("Sprites/Default"));
            set = ScriptableObject.CreateInstance<BattleGrassSet>();
            // 풀 크기는 화면을 보며 바꾸는 값이라 기본값에 기대지 않고 여기서 고정한다.
            SetField(set, "minHeight", 0.12f);
            SetField(set, "maxHeight", 0.20f);
            SetField(set, "pointMinHeight", 0.22f);
            SetField(set, "pointMaxHeight", 0.30f);
            SetField(set, "pushStrength", 0f); // 화면 밖 판정 폭 시험이 바람 값만 보게 한다
        }

        private readonly bool depthSorting = BattleOptimization.DepthSorting;

        [TearDown]
        public void TearDown()
        {
            BattleOptimization.DepthSorting = depthSorting;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(set);
            Object.DestroyImmediate(clumps);
            Object.DestroyImmediate(material);
        }

        private BattleGrassView MakeView(bool usable)
        {
            if (usable)
            {
                SetField(set, "clumps", clumps);
                SetField(set, "material", material);
            }
            var view = go.AddComponent<BattleGrassView>();
            SetField(view, "grassSet", set);
            return view;
        }

        private static void SetField(object target, string name, object value)
            => target.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(target, value);

        private MeshRenderer[] ActiveRows() => go.GetComponentsInChildren<MeshRenderer>(false);

        // 풀과 바닥이 다른 자국 값을 쓰면 눌린 풀과 어두워진 바닥의 윤곽이 어긋난다.
        [Test]
        public void FloorMaterial_GetsSameTrailAsGrass_AndBlankWhenHidden()
        {
            var view = MakeView(true);
            var floor = new Material(Shader.Find("Game/BattleFloorSplat"));
            var grass = new Material(Shader.Find("Game/BattleGrass"));
            SetField(set, "material", grass);
            SetField(set, "pressEdge", 0.33f);
            SetField(set, "pressMinHeight", 0.41f);
            SetField(set, "pressMinFlowerHeight", 0.62f);
            try
            {
                view.Configure(null, 13);
                view.ApplyTrailTo(floor);
                var used = ActiveRows()[0].sharedMaterial;
                Assert.AreSame(used.GetTexture("_TrailMap"), floor.GetTexture("_TrailMap"));
                Assert.AreEqual(used.GetVector("_Trail"), floor.GetVector("_Trail"));
                Assert.AreEqual(1f / 13f, floor.GetVector("_Trail").x, 1e-5f);
                Assert.AreEqual(0.33f, floor.GetFloat("_TrailEdge"), 1e-5f);
                Assert.AreEqual(0.33f, used.GetFloat("_TrailEdge"), 1e-5f);
                Assert.AreEqual(new Vector4(0.41f, 0.62f, 0f, 0f), used.GetVector("_TrailKeep"));
                view.Hide();
                view.ApplyTrailTo(floor);
                Assert.AreSame(Texture2D.blackTexture, floor.GetTexture("_TrailMap"));
            }
            finally
            {
                Object.DestroyImmediate(floor);
                Object.DestroyImmediate(grass);
            }
        }

        [TestCase(13)]
        [TestCase(45)]
        public void Rows_CoverWholeFloor(int tiles)
        {
            const int rowsPerTile = 8;
            var half = tiles * BattleFloorGeometry.TileSize * 0.5f;
            var spacing = BattleFloorGeometry.TileSize / rowsPerTile;
            var last = BattleGrassGeometry.RowCount(tiles, rowsPerTile) - 1;

            Assert.AreEqual(-half + spacing * 0.5f, BattleGrassGeometry.RowRootY(0, tiles, rowsPerTile), 1e-3f);
            Assert.AreEqual(half - spacing * 0.5f, BattleGrassGeometry.RowRootY(last, tiles, rowsPerTile), 1e-3f);
        }

        [Test]
        public void SortingOrder_LowerFootIsInFront_AndFitsShortRange()
        {
            Assert.Greater(BattleSortingOrder.FromFootY(-1f), BattleSortingOrder.FromFootY(1f));
            var half = BattleFloorGeometry.MaxTilesPerAxis * BattleFloorGeometry.TileSize * 0.5f;
            Assert.Less(BattleSortingOrder.FromFootY(-half - 1f), 30000); // 체력 게이지(30000)보다 아래
            Assert.Greater(BattleSortingOrder.FromFootY(half + 1f), -30000); // 바닥(-30000)보다 위
        }

        [Test]
        public void Configure_FrontRows_RootsStayNearFoot([Values] bool byDepth)
        {
            BattleOptimization.DepthSorting = byDepth;
            var view = MakeView(true);
            view.Configure(null, 4);

            const float footY = 0.3f;
            var hasFront = false;
            foreach (var row in ActiveRows())
            {
                var (order, z) = BattleSortingOrder.At(footY, byDepth);
                if (byDepth ? row.transform.position.z >= z : row.sortingOrder <= order) continue;
                hasFront = true;
                // 유닛 앞에 그려지는 풀의 뿌리는 발보다 최대 0.0625m까지만 위에 있다 - 넓어지면 풀이 허리까지 덮는다.
                Assert.LessOrEqual(row.transform.position.y + set.VerticalJitter, footY + 0.0625f + 0.01f);
            }
            Assert.IsTrue(hasFront);
        }

        [Test]
        public void Configure_SmallerFieldAfterLarger_LeavesNoExtraRows()
        {
            var view = MakeView(true);
            view.Configure(null, 6);
            Assert.AreEqual(6 * set.RowsPerTile, ActiveRows().Length);
            view.Configure(null, 4);
            Assert.AreEqual(4 * set.RowsPerTile, ActiveRows().Length);
            view.Configure(null, 6);
            Assert.AreEqual(6 * set.RowsPerTile, ActiveRows().Length);
        }

        [Test]
        public void Configure_RowsShareMeshAndMaterial_AndSitBehindUnits()
        {
            var view = MakeView(true);
            view.Configure(null, 4);
            var rows = ActiveRows();
            foreach (var row in rows)
            {
                Assert.AreSame(rows[0].sharedMaterial, row.sharedMaterial);
                Assert.AreSame(rows[0].GetComponent<MeshFilter>().sharedMesh, row.GetComponent<MeshFilter>().sharedMesh);
                Assert.Greater(row.transform.position.z, BattleSortingOrder.At(row.transform.position.y, BattleOptimization.DepthSorting).Z);
            }
        }

        [Test]
        public void Configure_WithoutLayoutAfterDirtLayout_ClearsDirtAndTones()
        {
            Object.DestroyImmediate(material);
            material = new Material(Shader.Find("Game/BattleGrass"));
            var floorSet = ScriptableObject.CreateInstance<BattleFloorSet>();
            var splat = new Texture2D(5, 5);
            var layout = new BattleFloorLayout(floorSet, new BattleFloorMap(4, new byte[25], new byte[25], 7), splat, 1, 2, 4);
            var view = MakeView(true);

            view.Configure(layout, 4);
            var used = ActiveRows()[0].sharedMaterial;
            Assert.AreSame(splat, used.GetTexture("_Splat"));
            Assert.AreEqual(7f, used.GetFloat("_Seed"));
            Assert.AreEqual(0.3f, used.GetVector("_ToneCut").x, 1e-4f);
            view.Configure(null, 4);
            Assert.AreSame(Texture2D.blackTexture, used.GetTexture("_Splat"));
            Assert.AreEqual(0f, used.GetFloat("_Seed"));
            Assert.AreEqual(Vector4.zero, used.GetVector("_Origin"));
            Assert.Less(used.GetVector("_ToneCut").x, 0f, "빈 스플랫의 0이 어두운 색으로 읽히면 안 된다");
            Assert.Greater(used.GetVector("_ToneCut").y, 1f);

            Object.DestroyImmediate(floorSet);
            Object.DestroyImmediate(splat);
        }

        private Material ApplySet(int depth)
        {
            Object.DestroyImmediate(clumps);
            clumps = new Texture2DArray(4, 2, depth, TextureFormat.RGBA32, false);
            Object.DestroyImmediate(material);
            material = new Material(Shader.Find("Game/BattleGrass"));
            SetField(set, "clumps", clumps);
            SetField(set, "material", material);
            set.ApplyTo(material);
            return material;
        }

        [Test]
        public void PointGrass_SplitsLayersByKind_AndExtendsBounds()
        {
            var applied = ApplySet(11);
            Assert.AreEqual(new Vector4(4f, 2f, 5f, 0f), applied.GetVector("_KindCount"));
            Assert.AreEqual(new Vector4(0.02f, 0.01f, 0f, 0f), applied.GetVector("_KindRatio"));
            Assert.AreEqual(0.30f, set.MaxHeight, 1e-5f, "화면 밖 판정은 포인트 풀 높이까지 포함한다");
            Assert.AreEqual(0.20f, applied.GetVector("_HeightRange").y, 1e-5f, "일반 풀 높이는 그대로");
        }

        [TestCase(4)]
        [TestCase(7)]
        public void PointGrass_OldClumpArray_FallsBackToCommonOnly(int depth)
        {
            var applied = ApplySet(depth);
            Assert.AreEqual(new Vector4(depth, 0f, 0f, 0f), applied.GetVector("_KindCount"));
            Assert.AreEqual(Vector4.zero, applied.GetVector("_KindRatio"));
            Assert.AreEqual(0.20f, set.MaxHeight, 1e-5f);
        }

        // 그림 띠만 늘리고 장 수를 안 바꾸면 넓은 잎이 일반 풀로 섞인다(Docs/설계/166번 §12) - 띠를 바꾸면 풀 세트의 장 수와 이 기대값을 함께 고친다.
        [Test]
        public void PointGrass_ProjectAsset_LayerCountsMatchClumpStrip()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<BattleGrassSet>("Assets/Prefabs/ScriptableObejct/BattleGrassSet.asset");
            var target = new Material(Shader.Find("Game/BattleGrass"));
            asset.ApplyTo(target);
            Assert.AreEqual(new Vector4(6f, 5f, 5f, 0f), target.GetVector("_KindCount"), "일반 6 · 넓은 잎·키 큰 풀 5 · 꽃 5");
            Object.DestroyImmediate(target);
        }

        [Test]
        public void PointGrass_RatiosNeverExceedWhole()
        {
            SetField(set, "leafRatio", 0.9f);
            SetField(set, "flowerRatio", 0.4f);
            var ratio = ApplySet(11).GetVector("_KindRatio");
            Assert.AreEqual(0.4f, ratio.y, 1e-5f);
            Assert.AreEqual(1f, ratio.x + ratio.y, 1e-5f);
        }

        // 배치 화면과 전투 시작이 같은 바닥을 각각 깔아도 바람 방향이 바뀌면 안 된다(Docs/설계/168번 §3).
        [Test]
        public void Wind_SameLayoutKeepsDirection_AndEveryDirectionAppears()
        {
            Assert.AreEqual(BattleGrassWind.DirectionIndex(77, 3, 5, 8), BattleGrassWind.DirectionIndex(77, 3, 5, 8));
            var random = new System.Random(1);
            var counts = new int[8];
            for (var i = 0; i < 800; i++) counts[BattleGrassWind.DirectionIndex(random.Next(), random.Next(32), random.Next(32), 8)]++;
            foreach (var count in counts) Assert.That(count, Is.InRange(60, 140));
        }

        [Test]
        public void Wind_LeanFollowsDirection_AndWidensBounds()
        {
            SetField(set, "windStrength", 0.5f);
            var applied = ApplySet(11);
            set.ApplyWindTo(applied, null);
            var lean = applied.GetVector("_WindLean");
            Assert.AreEqual(1f, new Vector2(lean.x, lean.y).magnitude, 1e-4f);
            Assert.AreEqual(0.5f, lean.z, 1e-4f);
            Assert.Greater(lean.x, 0f);
            Assert.Less(lean.y, 0f, "첫 방향은 왼쪽 위 → 오른쪽 아래");
            var flow = applied.GetVector("_WindFlow");
            Assert.Greater(Vector2.Dot(new Vector2(flow.x, flow.y), new Vector2(lean.x, lean.y)), 0f, "물결은 풀이 눕는 쪽으로 흐른다");

            var windy = set.HorizontalOverhang;
            SetField(set, "windStrength", 0f);
            Assert.AreEqual(0.30f * 0.5f, windy - set.HorizontalOverhang, 1e-4f);
            set.ApplyWindTo(applied, null);
            Assert.AreEqual(0f, applied.GetVector("_WindLean").z);
        }

        // 넓히지 않으면 화면 가장자리에서 풀이 갑자기 사라진다(Docs/설계/168번 §4.6).
        [Test]
        public void WindShape_PassesTuning_AndWidensBounds()
        {
            SetField(set, "depthLean", 0.5f);
            SetField(set, "swayStrength", 0.1f);
            SetField(set, "swaySpeed", 0.7f);
            SetField(set, "windFrames", 12);
            var applied = ApplySet(11);
            set.ApplyWindTo(applied, null);
            Assert.AreEqual(new Vector4(0.5f, 0.1f, 0.7f, 12f), applied.GetVector("_WindShape"));

            var swaying = set.HorizontalOverhang;
            Assert.AreEqual(0.30f * Mathf.Sqrt(1.25f), set.MaxScreenHeight, 1e-4f);
            SetField(set, "swayStrength", 0f);
            SetField(set, "depthLean", 0f);
            Assert.AreEqual(0.30f * 0.1f, swaying - set.HorizontalOverhang, 1e-4f);
            Assert.AreEqual(set.MaxHeight, set.MaxScreenHeight, 1e-5f);
        }

        // 바람 속도는 전투마다 정해지고, 느려도 반짝임 모양이 같게 비교 거리를 유지한다.
        [Test]
        public void WindSpeed_StaysInRange_AndKeepsGlintDistance()
        {
            var random = new System.Random(7);
            var values = Enumerable.Range(0, 500).Select(_ => BattleGrassWind.Fraction(random.Next(), random.Next(32), random.Next(32))).ToArray();
            Assert.GreaterOrEqual(values.Min(), 0f);
            Assert.LessOrEqual(values.Max(), 1f);
            Assert.Less(values.Min(), 0.05f);
            Assert.Greater(values.Max(), 0.95f);
            Assert.AreEqual(BattleGrassWind.Fraction(77, 3, 5), BattleGrassWind.Fraction(77, 3, 5));

            var applied = ApplySet(11);
            foreach (var speed in new[] { 1.5f, 2.25f, 3f })
            {
                SetField(set, "minWindSpeed", speed);
                SetField(set, "maxWindSpeed", speed);
                set.ApplyWindTo(applied, null);
                Assert.AreEqual(speed, set.WindSpeed(null), 1e-5f);
                Assert.AreEqual(0.75f, applied.GetVector("_WindScale").z * speed, 1e-4f);
            }
            SetField(set, "minWindSpeed", 0f);
            SetField(set, "maxWindSpeed", 0f);
            set.ApplyWindTo(applied, null);
            Assert.AreEqual(0f, applied.GetVector("_WindScale").z);
        }

        // 바람 밝기(Docs/설계/169번 §5) - 바람을 끄면 함께 꺼진다.
        [Test]
        public void WindGlint_PassesTuning_AndStopsWithoutWind()
        {
            SetField(set, "windStrength", 0.5f);
            SetField(set, "glintStrength", 1.2f);
            SetField(set, "glintShare", 0.4f);
            var applied = ApplySet(11);
            set.ApplyWindTo(applied, null);
            var glint = applied.GetVector("_Glint");
            Assert.AreEqual(1.2f, glint.x, 1e-5f);
            Assert.AreEqual(0.4f, glint.y, 1e-5f);
            Assert.Greater(glint.w, 0f);
            SetField(set, "windStrength", 0f);
            set.ApplyWindTo(applied, null);
            Assert.AreEqual(0f, applied.GetVector("_Glint").x);
        }

        // 로딩 때 준비(Docs/설계/170번 §5) - 전투 전에는 보이지 않고, 깔 때 새 줄을 만들지 않으며, 깔린 풀은 건드리지 않는다.
        [Test]
        public void Prewarm_StaysHidden_AndIsReusedByConfigure()
        {
            var view = MakeView(true);
            view.Prewarm(6);
            Assert.IsEmpty(ActiveRows());
            var made = go.GetComponentsInChildren<MeshRenderer>(true).Length;
            view.Configure(null, 4);
            Assert.AreEqual(4 * set.RowsPerTile, ActiveRows().Length);
            view.Prewarm(6);
            Assert.AreEqual(4 * set.RowsPerTile, ActiveRows().Length);
            Assert.AreEqual(made, go.GetComponentsInChildren<MeshRenderer>(true).Length);
        }

        [Test]
        public void SteppedLoadingTask_RunsEveryStep_EvenAfterException()
        {
            var ran = 0;
            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException"));
            var routine = new SteppedSceneLoadingTask("준비", new System.Action[] { () => throw new System.InvalidOperationException(), () => ran++, () => ran++ }).Run();
            var frames = 0;
            while (routine.MoveNext()) frames++;
            Assert.AreEqual(2, ran);
            Assert.AreEqual(3, frames, "한 프레임에 한 단계");
        }

        // 다음 단계를 꺼내다 실패해도 로딩이 멈추면 안 된다(Docs/설계/170번 §8).
        [Test]
        public void SteppedLoadingTask_Finishes_WhenStepListThrows()
        {
            var ran = 0;
            System.Collections.Generic.IEnumerable<System.Action> Steps()
            {
                yield return () => ran++;
                throw new System.InvalidOperationException();
            }
            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException"));
            var routine = new SteppedSceneLoadingTask("준비", Steps()).Run();
            var frames = 0;
            while (routine.MoveNext()) frames++;
            Assert.AreEqual(1, ran);
            Assert.AreEqual(1, frames);
        }

        private sealed class CountingLayoutSource : IBattleFloorLayoutSource
        {
            public int Taken;

            public bool TryTakeLayout(int tilesPerAxis, out BattleFloorLayout layout)
            {
                Taken++;
                layout = null;
                return false;
            }
        }

        // 준비가 배치를 꺼내면 상행용으로 만든 배치 순서가 하나 소모된다(Docs/설계/170번 §5).
        [Test]
        public void FloorPrewarm_MakesHiddenRows_WithoutTakingLayout()
        {
            MakeView(true);
            var floor = go.AddComponent<BattleBackgroundGridView>();
            var source = new CountingLayoutSource();
            floor.SetLayoutSource(source);
            floor.Prewarm();
            Assert.AreEqual(0, source.Taken);
            Assert.GreaterOrEqual(go.GetComponentsInChildren<MeshRenderer>(true).Length, BattleFloorGeometry.MaxTilesPerAxis * set.RowsPerTile);
            Assert.IsFalse(go.GetComponentsInChildren<MeshRenderer>(false).Any(renderer => renderer.enabled), "전투 전에는 보이지 않는다");
        }

        [Test]
        public void Wind_EmptyAngleList_DoesNotThrow()
        {
            SetField(set, "windAngles", new float[0]);
            var applied = ApplySet(11);
            set.ApplyWindTo(applied, null);
            Assert.Greater(applied.GetVector("_WindLean").x, 0f);
        }

        [Test]
        public void Configure_WithoutUsableSet_WarnsOnceAndShowsNothing()
        {
            var view = MakeView(false);
            LogAssert.Expect(LogType.Warning, new Regex(nameof(BattleGrassView)));
            view.Configure(null, 4);
            view.Configure(null, 4);
            Assert.IsEmpty(ActiveRows());
        }
    }
}
