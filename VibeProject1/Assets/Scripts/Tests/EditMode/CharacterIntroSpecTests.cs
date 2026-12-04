using System;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>인물 등장 연출 데이터 해석(설계 140 §6) - Person 시트 IntroCrop(그림 비율 좌표)·IntroFilter(Gray / Tint:색).</summary>
    public class CharacterIntroSpecTests
    {
        [Test]
        public void ParseCrop_Valid()
        {
            Assert.IsTrue(CharacterIntroSpec.TryParseCrop("0.2,0.55,0.6,0.4", out var crop));
            Assert.AreEqual(new Rect(0.2f, 0.55f, 0.6f, 0.4f), crop);
        }

        [Test]
        public void ParseCrop_Empty_DefaultUpperBody()
        {
            Assert.IsTrue(CharacterIntroSpec.TryParseCrop("", out var crop));
            Assert.AreEqual(CharacterIntroSpec.DefaultCrop, crop);
        }

        [TestCase("0.2,0.5,0.6")]
        [TestCase("a,b,c,d")]
        [TestCase("0.5,0.5,0.6,0.4")]   // 오른쪽이 1을 넘는다
        [TestCase("0,0,0,0.4")]         // 폭 0
        public void ParseCrop_Invalid(string text) => Assert.IsFalse(CharacterIntroSpec.TryParseCrop(text, out _));

        [Test]
        public void ParseFilter_GrayAndTint()
        {
            Assert.IsTrue(CharacterIntroSpec.TryParseFilter("Gray", out var gray));
            Assert.AreEqual(1f, gray.GrayAmount);
            Assert.AreEqual(Color.white, gray.Tint);

            Assert.IsTrue(CharacterIntroSpec.TryParseFilter("Tint:#3366CC", out var tint));
            Assert.AreEqual(1f, tint.GrayAmount);
            Assert.AreEqual(0.4f, tint.Tint.g, 0.01f);

            Assert.IsTrue(CharacterIntroSpec.TryParseFilter("", out var none));
            Assert.AreEqual(1f, none.GrayAmount, "빈칸은 흑백");
            Assert.IsFalse(CharacterIntroSpec.TryParseFilter("Sepia", out _));
            Assert.IsFalse(CharacterIntroSpec.TryParseFilter("Tint:nope", out _));
        }
    }
}
