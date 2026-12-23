using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 유닛 종류별 시각 정의 단일화(설계 130) - 아이콘·그림·그림 대체 도형을 라이브러리 항목 하나에서 읽고, 로스터 아이콘도 같은 항목을 따른다.
    /// </summary>
    public class UnitVisualSourceTests
    {
        private readonly List<Object> created = new();
        private Sprite warriorIcon, warriorShape, wagonIcon, wagonShape;
        private AnimatorOverrideController warriorArt;
        private UnitAnimatorLibrary library;

        [SetUp]
        public void SetUp()
        {
            warriorIcon = MakeSprite("WarriorIcon");
            warriorShape = MakeSprite("WarriorShape");
            wagonIcon = MakeSprite("WagonIcon");
            wagonShape = MakeSprite("WagonShape");
            warriorArt = new AnimatorOverrideController();
            created.Add(warriorArt);

            var warrior = new UnitAnimatorLibrary.Entry("Warrior", warriorArt, default);
            warrior.SetPlaceholders(warriorIcon, warriorShape);
            var wagon = new UnitAnimatorLibrary.Entry("Wagon", null, default);
            wagon.SetPlaceholders(wagonIcon, wagonShape);
            library = ScriptableObject.CreateInstance<UnitAnimatorLibrary>();
            created.Add(library);
            library.SetEntries(new List<UnitAnimatorLibrary.Entry> { warrior, wagon });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void Key_MapsMercenaryClassAndAssetKind()
        {
            Assert.AreEqual("Archer", UnitVisualKey.Of(new PlaceholderMercenaryUnit("Archer01", "궁수", null, "Archer")));
            Assert.AreEqual("Wagon", UnitVisualKey.Of(new PlaceholderFormationUnit("w", "마차", null, FormationUnitKind.Wagon)));
            Assert.AreEqual("Facility", UnitVisualKey.Of(new PlaceholderFormationUnit("f", "시설", null, FormationUnitKind.Facility)));
            Assert.IsNull(UnitVisualKey.Of(new PlaceholderFormationUnit("c", "직업 없는 캐릭터", null, FormationUnitKind.Character)));
            Assert.IsNull(UnitVisualKey.Of(null));
        }

        [Test]
        public void Source_ReadsIconAndArtPlaceholderFromEntry()
        {
            var source = new UnitArtSource(library);
            Assert.AreSame(warriorIcon, source.IconOf("Warrior"));
            Assert.AreSame(warriorShape, source.ArtPlaceholderOf("Warrior"));
            Assert.AreSame(wagonIcon, source.IconOf("Wagon"));
            Assert.AreSame(wagonShape, source.ArtPlaceholderOf("Wagon"));
            Assert.AreSame(warriorArt, source.Find("Warrior").Controller);
        }

        [Test]
        public void Source_EntryWithoutArt_FindsNoArt()
        {
            var art = new UnitArtSource(library).Find("Wagon");
            Assert.IsNull(art.Controller, "그림 없는 항목은 그림 자리에 대체 도형을 쓴다");
            Assert.IsNull(art.Projectile);
        }

        [Test]
        public void Source_MissingEntryOrLibrary_ReturnsNull()
        {
            var source = new UnitArtSource(library);
            Assert.IsNull(source.IconOf("Monster"));
            Assert.IsNull(source.ArtPlaceholderOf(null));
            Assert.IsNull(new UnitArtSource(null).IconOf("Warrior"), "옛 씬(라이브러리 미배선)");
        }

        [Test]
        public void Roster_IconsFollowLibraryEntries()
        {
            var go = new GameObject(nameof(UnitVisualSourceTests));
            created.Add(go);
            // 로스터는 조회 서비스를 DI로 받는다(설계 130 검진 8번).
            var dependencyManager = go.AddComponent<DependencyManager>();
            dependencyManager.Register<IUnitVisualReader>(new UnitArtSource(library));
            var roster = go.AddComponent<PlaceholderCaravanRosterProvider>();
            roster.ResolveDependencies(dependencyManager);

            Assert.AreSame(warriorIcon, roster.GetClassIcon("Warrior"));
            Assert.AreSame(wagonIcon, roster.GetKindIcon(FormationUnitKind.Wagon));
            Assert.IsNull(roster.GetKindIcon(FormationUnitKind.Facility), "항목 없음");
        }

        // 채택 내보내기가 그림만 바꿀 때 같은 항목의 다른 값(화살 그림·아이콘·대체 도형)은 그대로여야 한다(설계 130 후속).
        [Test]
        public void SetArt_ExistingEntry_KeepsOtherValues()
        {
            var arrow = MakeSprite("Arrow");
            library.FindEntry("Warrior").SetProjectile(arrow, new Vector2(0.1f, 0.2f));
            var newArt = new AnimatorOverrideController();
            created.Add(newArt);
            var facings = new UnitArtFacings(UnitArtFacing.Left, UnitArtFacing.Right, UnitArtFacing.Left);

            library.SetArt("Warrior", newArt, facings);

            var entry = library.FindEntry("Warrior");
            Assert.AreSame(newArt, entry.Front);
            Assert.AreEqual(facings, entry.Facings);
            Assert.AreSame(arrow, entry.ProjectileSprite);
            Assert.AreEqual(new Vector2(0.1f, 0.2f), entry.ProjectileLaunchOffset);
            Assert.AreSame(warriorIcon, entry.Icon);
            Assert.AreSame(warriorShape, entry.ArtPlaceholder);
            Assert.AreSame(wagonIcon, library.FindEntry("Wagon").Icon, "다른 항목은 그대로");
            Assert.AreEqual(2, library.Entries.Count);
        }

        [Test]
        public void SetArt_NewKind_AddsEntryInKindOrder()
        {
            var art = new AnimatorOverrideController();
            created.Add(art);

            library.SetArt("Archer", art, default);

            CollectionAssert.AreEqual(new[] { "Archer", "Wagon", "Warrior" }, System.Linq.Enumerable.Select(library.Entries, e => e.UnitKind));
            Assert.AreSame(art, library.FindEntry("Archer").Front);
            Assert.IsNull(library.FindEntry("Archer").Icon, "아이콘·대체 도형은 기본값 채우기 메뉴가 채운다");
        }

        // 그림 방식 전환(설계 153 §6.1) - Parts면 파츠 Override와 파츠 프리팹, Frames면 기존 front와 프리팹 없음.
        [Test]
        public void Source_PartsMode_FindsPartsControllerAndRig()
        {
            var (parts, rig) = AddParts("Warrior");
            library.SetArtMode(UnitArtMode.Parts);

            var art = new UnitArtSource(library).Find("Warrior");

            Assert.AreSame(parts, art.Controller);
            Assert.AreSame(rig, art.Rig);
        }

        [Test]
        public void Source_PartsMode_EntryWithoutParts_FindsNoArt()
        {
            library.SetArtMode(UnitArtMode.Parts);

            var art = new UnitArtSource(library).Find("Warrior");

            Assert.IsNull(art.Controller, "파츠가 없으면 프레임으로 대신하지 않고 그림 없음(대체 도형)");
            Assert.IsNull(art.Rig);
        }

        [Test]
        public void Source_FramesMode_RigIsNull()
        {
            AddParts("Warrior");

            var art = new UnitArtSource(library).Find("Warrior");

            Assert.AreEqual(UnitArtMode.Frames, library.ArtMode, "직렬화 기본값");
            Assert.AreSame(warriorArt, art.Controller);
            Assert.IsNull(art.Rig);
        }

        [Test]
        public void ArtOf_PartsMode_CarriesRig()
        {
            var (parts, rig) = AddParts("Warrior");
            library.SetArtMode(UnitArtMode.Parts);

            var visual = new UnitArtSource(library).ArtOf("Warrior");

            Assert.AreSame(parts, visual.Controller);
            Assert.AreSame(rig, visual.Rig);
            Assert.AreSame(warriorShape, visual.Placeholder);
        }

        [Test]
        public void SetParts_ExistingEntry_KeepsFrontAndOtherValues()
        {
            var (parts, rig) = AddParts("Warrior");

            var entry = library.FindEntry("Warrior");
            Assert.AreSame(warriorArt, entry.Front);
            Assert.AreSame(parts, entry.Parts);
            Assert.AreSame(rig, entry.PartsRig);
            Assert.AreSame(warriorIcon, entry.Icon);
            Assert.AreEqual(2, library.Entries.Count);
        }

        // ===== 공격 이펙트 힌트(설계 155 §5.3) - 파츠 방식이고 그림이 있을 때만 =====

        [Test]
        public void AttackEffect_PartsMode_ReturnsSprites()
        {
            AddParts("Warrior");
            var fx = new[] { MakeSprite("fx1"), MakeSprite("fx2") };
            library.FindEntry("Warrior").SetAttackEffect(fx);
            library.SetArtMode(UnitArtMode.Parts);

            var art = new UnitArtSource(library).Find("Warrior").AttackEffect;
            CollectionAssert.AreEqual(fx, art.Sprites);
        }

        [Test]
        public void AttackEffect_FramesMode_ReturnsNull()
        {
            AddParts("Warrior");
            library.FindEntry("Warrior").SetAttackEffect(new[] { MakeSprite("fx1") });
            library.SetArtMode(UnitArtMode.Frames);

            Assert.IsNull(new UnitArtSource(library).Find("Warrior").AttackEffect, "프레임 그림에는 궤적이 그려져 있다");
        }

        [Test]
        public void AttackEffect_NoSpritesOrNoParts_ReturnsNull()
        {
            library.FindEntry("Warrior").SetAttackEffect(new[] { MakeSprite("fx1") });
            library.SetArtMode(UnitArtMode.Parts);
            var source = new UnitArtSource(library);
            Assert.IsNull(source.Find("Warrior").AttackEffect, "파츠 그림 없음");

            AddParts("Warrior");
            library.FindEntry("Warrior").SetAttackEffect(new Sprite[0]);
            Assert.IsNull(new UnitArtSource(library).Find("Warrior").AttackEffect, "이펙트 그림 없음");
            Assert.IsNull(source.Find("Unknown").AttackEffect, "항목 없음");
        }

        [Test]
        public void AttackEffect_SameKind_ReturnsCachedInstance()
        {
            AddParts("Warrior");
            library.FindEntry("Warrior").SetAttackEffect(new[] { MakeSprite("fx1") });
            library.SetArtMode(UnitArtMode.Parts);
            var source = new UnitArtSource(library);
            Assert.AreSame(source.Find("Warrior").AttackEffect, source.Find("Warrior").AttackEffect);
        }

        private (AnimatorOverrideController parts, GameObject rig) AddParts(string kind)
        {
            var parts = new AnimatorOverrideController();
            created.Add(parts);
            var rig = new GameObject(kind + "_Parts");
            created.Add(rig);
            library.SetParts(kind, rig, parts);
            return (parts, rig);
        }

        private Sprite MakeSprite(string name)
        {
            var texture = new Texture2D(2, 2);
            created.Add(texture);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
            sprite.name = name;
            created.Add(sprite);
            return sprite;
        }
    }
}
