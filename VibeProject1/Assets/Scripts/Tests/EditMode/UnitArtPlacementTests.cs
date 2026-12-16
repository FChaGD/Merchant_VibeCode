using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Tests
{
    /// <summary>
    /// 그림 자리 표시 분기(설계 130 §6.4, 검진 4번) - 대체 도형·옛 씬 아이콘·기본 사각형 폴백과, 정비창 칸 아이콘의 그림/대체 도형/출발 칸 원,
    /// 그리고 칸을 다시 그려도 같은 그림이면 대기가 처음으로 돌아가지 않는지(검진 1번).
    /// </summary>
    public class UnitArtPlacementTests
    {
        private static readonly Color Hidden = new(1f, 1f, 1f, 0f);

        private readonly List<Object> created = new();
        private GameObject go;
        private Image image;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            image = go.GetComponent<Image>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void Placeholder_DrawsShapeWithUiTintAndAlpha()
        {
            var shape = MakeSprite("Shape");
            new UnitArtVisual(null, default, shape).ApplyPlaceholderTo(image, MakeSprite("Icon"), 0.5f);

            Assert.AreSame(shape, image.sprite);
            var expected = UnitArtSource.UiPlaceholderTint;
            expected.a = 0.5f;
            Assert.AreEqual(expected, image.color);
            Assert.IsTrue(image.enabled);
        }

        [Test]
        public void NoPlaceholder_FallsBackToIconUntinted()
        {
            var icon = MakeSprite("Icon");
            new UnitArtVisual(null, default, null).ApplyPlaceholderTo(image, icon);

            Assert.AreSame(icon, image.sprite, "옛 씬(라이브러리 미배선)");
            Assert.AreEqual(Color.white, image.color);
        }

        [Test]
        public void NoPlaceholderNoIcon_DrawsDefaultSquareAndKeepsImageEnabled()
        {
            image.enabled = false;
            default(UnitArtVisual).ApplyPlaceholderTo(image, null);

            Assert.AreSame(BattlePlaceholderSprite.WhiteSquare, image.sprite);
            Assert.AreEqual(UnitArtSource.UiPlaceholderTint, image.color);
            Assert.IsTrue(image.enabled, "바탕을 끄면 칸 아이콘이 입력을 잃는다(검진 6번)");
        }

        [Test]
        public void PlaceholderSprites_DestroyedCache_IsRebuilt()
        {
            // 에디터에서 씬을 새로 열면 캐시한 도형이 파괴된다 - 파괴된 참조를 돌려주면 안 된다.
            Object.DestroyImmediate(BattlePlaceholderSprite.WhiteSquare);
            Object.DestroyImmediate(BattlePlaceholderSprite.WhiteCircle);
            Object.DestroyImmediate(BattleGaugeSprite.Centered);

            Assert.IsTrue(BattlePlaceholderSprite.WhiteSquare != null);
            Assert.IsTrue(BattlePlaceholderSprite.WhiteCircle != null);
            Assert.IsTrue(BattleGaugeSprite.Centered != null);
        }

        [Test]
        public void IconView_NoArt_DrawsPlaceholder()
        {
            var (icon, _, _) = CreateIconView();
            var shape = MakeSprite("Shape");
            icon.Bind(Unit(), new UnitArtVisual(null, default, shape), still: false);

            Assert.AreSame(shape, image.sprite);
            Assert.AreEqual(UnitArtSource.UiPlaceholderTint, image.color);
        }

        [Test]
        public void IconView_WithArt_ShowsArtAndKeepsTransparentInputImage()
        {
            var (icon, art, _) = CreateIconView();
            icon.Bind(Unit(), new UnitArtVisual(UnitArtTestFixtures.MakeController(created), default, null), still: false);

            Assert.IsTrue(art.IsShowing);
            Assert.AreEqual(Hidden, image.color);
            Assert.IsTrue(image.enabled, "투명 바탕이 클릭·드래그를 받는다");
        }

        [Test]
        public void IconView_MovingOrigin_DrawsCircleAndHidesArt()
        {
            var (icon, art, _) = CreateIconView();
            icon.Bind(Unit(), new UnitArtVisual(UnitArtTestFixtures.MakeController(created), default, null), still: false);
            icon.SetMovingOrigin(true);

            Assert.IsFalse(art.IsShowing);
            Assert.AreSame(BattlePlaceholderSprite.WhiteCircle, image.sprite);
            Assert.AreEqual(new Color(0f, 0f, 0f, 0.45f), image.color);
        }

        [Test]
        public void IconView_RebindSameArt_DoesNotRestartIdle()
        {
            var (icon, _, animator) = CreateIconView();
            var art = new UnitArtVisual(UnitArtTestFixtures.MakeController(created), default, null);
            icon.Bind(Unit(), art, still: false);
            // 재생이 진행된 상태를 흉내 낸다 - 대기에서 벗어난 상태로 두고, 다시 바인딩이 대기를 처음부터 걸면 되돌아온다.
            animator.Play(UnitAnimatorNames.Walk, 0, 0f);
            animator.Update(0f);

            icon.Bind(Unit(), art, still: false);
            animator.Update(0f);

            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(UnitAnimatorNames.Walk), "칸을 다시 그려도 같은 그림이면 재생을 이어 간다");
        }

        private (FormationUnitIconView icon, UnitArtImageView art, Animator animator) CreateIconView()
        {
            var icon = go.AddComponent<FormationUnitIconView>();
            var art = UnitArtTestFixtures.CreateArtView(go.transform, out var animator);
            UnitArtTestFixtures.SetField(icon, "iconImage", image);
            UnitArtTestFixtures.SetField(icon, "artView", art);
            return (icon, art, animator);
        }

        private static IFormationUnit Unit() => new PlaceholderMercenaryUnit("Warrior01", "전사", null, "Warrior");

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
