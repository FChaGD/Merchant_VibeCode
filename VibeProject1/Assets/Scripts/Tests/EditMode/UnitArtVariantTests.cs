using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 한 적 타입에 외형 여러 벌(설계 150) - 외형 뽑기 규칙, 배틀 테스트 항목의 외형 유지, 실제 라이브러리 에셋의 판정 시점 통일.
    /// 타격 시점을 외형마다 그 그림의 클립에서 읽으므로, 한 클립만 고치면 "외형만 다른 변형"이 깨진다 - 에셋 검사가 막는다.
    /// </summary>
    public class UnitArtVariantTests
    {
        private const string LibraryPath = "Assets/Art/Units/UnitAnimatorLibrary.asset";

        private readonly List<Object> created = new();
        private UnitAnimatorLibrary library;

        [SetUp]
        public void SetUp()
        {
            library = Make<UnitAnimatorLibrary>();
            var marauder = new UnitAnimatorLibrary.Entry("Marauder", Art(), default);
            marauder.SetVariantKinds(new[] { "Marauder2", "Marauder3", "NoArt", "Missing" });
            library.SetEntries(new List<UnitAnimatorLibrary.Entry>
            {
                marauder,
                new("Marauder2", Art(), default),
                new("Marauder3", Art(), default),
                new("NoArt", null, default),
                new("Monster", null, default),
            });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void Pick_ChoosesSelfAndVariantsWithArt()
        {
            var counts = new List<int>();
            var next = 0;
            var source = new UnitArtSource(library, count => { counts.Add(count); return next++; });

            var picked = Enumerable.Range(0, 3).Select(_ => source.PickArtKind("Marauder")).ToArray();

            CollectionAssert.AreEqual(new[] { "Marauder", "Marauder2", "Marauder3" }, picked);
            CollectionAssert.AreEqual(new[] { 3, 3, 3 }, counts, "그림 없는 항목·없는 이름은 후보에서 빠진다");
        }

        [Test]
        public void Pick_WithoutCandidates_ReturnsSameKind()
        {
            var source = new UnitArtSource(library, _ => throw new AssertionException("뽑을 후보가 없으면 난수를 쓰지 않는다"));
            Assert.AreEqual("Monster", source.PickArtKind("Monster"), "후보 목록 없음");
            Assert.AreEqual("Unknown", source.PickArtKind("Unknown"), "항목 없음");
            Assert.IsNull(source.PickArtKind(null));
            Assert.AreEqual("Marauder", UnitArtSource.None.PickArtKind("Marauder"), "라이브러리 없음");

            library.FindEntry("NoArt").SetVariantKinds(new[] { "Missing" });
            Assert.AreEqual("NoArt", source.PickArtKind("NoArt"), "자기 자신도 후보도 그림이 없음");
        }

        [Test]
        public void SetArt_KeepsVariantKinds()
        {
            library.SetArt("Marauder", Art(), default);
            CollectionAssert.AreEqual(new[] { "Marauder2", "Marauder3", "NoArt", "Missing" }, library.FindEntry("Marauder").VariantKinds);
        }

        [Test]
        public void BattleTestEntry_KeepsArtAcrossRebuilds()
        {
            var next = 0;
            var side = new BattleTestEnemySide(
                new TableEnemyTypeCompositionProvider(Make<EnemyStatsTableAsset>(), Make<EnemyEncounterCompositionTableAsset>()),
                new PlaceholderDamageFormula(), new LinearScanUnitSpatialQuery());
            side.SetVisualReader(new UnitArtSource(library, count => next++ % count));
            var first = AddMarauder(side);
            var second = AddMarauder(side);

            var firstArt = side.CreatePreviewUnit(first).AnimatorController;
            var secondArt = side.CreatePreviewUnit(second).AnimatorController;

            Assert.AreSame(library.Find("Marauder"), firstArt);
            Assert.AreSame(library.Find("Marauder2"), secondArt, "항목마다 따로 뽑는다");
            Assert.AreSame(firstArt, side.CreatePreviewUnit(first).AnimatorController, "리셋 뒤 다시 만들어도 같은 외형");
            Assert.AreSame(secondArt, side.CreatePreviewUnit(second).AnimatorController);
        }

        [Test]
        public void LibraryAsset_MarauderHasFourLooks()
        {
            var marauder = LoadLibrary().FindEntry("Marauder");
            CollectionAssert.AreEquivalent(new[] { "Marauder2", "Marauder3", "Marauder4" }, marauder.VariantKinds);
        }

        [Test]
        public void LibraryAsset_VariantsHaveClipsAndSameAttackTiming()
        {
            var asset = LoadLibrary();
            foreach (var entry in asset.Entries.Where(e => e.VariantKinds.Count > 0))
            {
                var baseTiming = UnitAttackTimingReader.Read(entry.Front);
                foreach (var kind in entry.VariantKinds.Append(entry.UnitKind))
                {
                    var art = asset.Find(kind);
                    Assert.IsNotNull(art, $"{kind}: 그림 없음");
                    foreach (var state in new[] { UnitAnimatorNames.Idle, UnitAnimatorNames.Walk, UnitAnimatorNames.Attack })
                        Assert.IsTrue(UnitAttackTimingReader.HasClip(art, state), $"{kind}: {state} 클립 없음");
                    var timing = UnitAttackTimingReader.Read(art);
                    Assert.Greater(timing.HitDelay, 0f, $"{kind}: 타격 Event 없음");
                    Assert.IsNull(UnitAttackTimingReader.Describe(kind, baseTiming, timing));
                }
            }
        }

        private static UnitAnimatorLibrary LoadLibrary() => AssetDatabase.LoadAssetAtPath<UnitAnimatorLibrary>(LibraryPath);

        private static BattleTestRoster.Entry AddMarauder(BattleTestEnemySide side)
        {
            var entry = side.Roster.Add(BattleTestUnitKind.Enemy("Marauder"), Vector2.zero);
            entry.StatsOverride = new BattleUnitStats(60f, 12f, 5f, 3f, 1f, 1.5f, 0f);
            return entry;
        }

        private AnimatorOverrideController Art()
        {
            var art = new AnimatorOverrideController();
            created.Add(art);
            return art;
        }

        private T Make<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            created.Add(asset);
            return asset;
        }
    }
}
