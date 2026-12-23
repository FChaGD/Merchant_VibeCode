using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>대사 강조 서식(기획 135 §5.5) - 굵게 구간에 창 바탕별 색을 입히고, 대본이 정한 색은 지키는지.</summary>
    public class DialogueEmphasisTests
    {
        [Test]
        public void Bold_GetsColorOfWindow()
        {
            Assert.AreEqual($"당신의 <b><color={DialogueEmphasis.OnDark}>이동은 계속된다</color></b>.", DialogueEmphasis.Apply("당신의 <b>이동은 계속된다</b>.", false));
            Assert.AreEqual($"<b><color={DialogueEmphasis.OnParchment}>이 지역은</color></b> 검문", DialogueEmphasis.Apply("<b>이 지역은</b> 검문", true));
        }

        [Test]
        public void EachBoldSection_IsColoredSeparately()
        {
            var c = DialogueEmphasis.OnParchment;
            Assert.AreEqual($"<b><color={c}>가</color></b> 나 <b><color={c}>다</color></b>", DialogueEmphasis.Apply("<b>가</b> 나 <b>다</b>", true));
        }

        [Test]
        public void ScriptColor_IsKept_AndGreenIsReadableOnParchment()
        {
            Assert.AreEqual("<b><color=red>돈</color></b>", DialogueEmphasis.Apply("<b><color=red>돈</color></b>", true));
            Assert.AreEqual($"<b><color={DialogueEmphasis.GreenOnParchment}>회복</color></b>", DialogueEmphasis.Apply("<b><color=green>회복</color></b>", true));
        }

        [Test]
        public void PlainText_IsUnchanged()
        {
            Assert.AreEqual("그냥 대사", DialogueEmphasis.Apply("그냥 대사", true));
            Assert.AreEqual(string.Empty, DialogueEmphasis.Apply(string.Empty, true));
            Assert.IsNull(DialogueEmphasis.Apply(null, false));
        }
    }
}
