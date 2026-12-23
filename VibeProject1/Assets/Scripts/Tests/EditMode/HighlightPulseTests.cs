using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>UI 펄스 강조 - 시작·끝이 투명해 끊겨 보이지 않는지, 정해진 시간이 온전한 펄스 횟수로 바뀌는지.</summary>
    public class HighlightPulseTests
    {
        [Test]
        public void Envelope_StartsAndEndsTransparent()
        {
            Assert.AreEqual(0f, MenuButtonHighlightView.Envelope(0f, true), 1e-4f);
            Assert.AreEqual(1f, MenuButtonHighlightView.Envelope(0.25f, true), 1e-4f);
            Assert.AreEqual(0f, MenuButtonHighlightView.Envelope(1f, true), 1e-4f);
        }

        [Test]
        public void Envelope_AfterIntro_ContinuesFromFull()
        {
            Assert.AreEqual(1f, MenuButtonHighlightView.Envelope(0f, false), 1e-4f);
            Assert.AreEqual(0f, MenuButtonHighlightView.Envelope(1f, false), 1e-4f);
        }

        [Test]
        public void PulseCount_IsWholePulses_AtLeastOne()
        {
            Assert.AreEqual(3, MenuButtonHighlightView.PulseCount(3f, 0f, 1f));
            Assert.AreEqual(3, MenuButtonHighlightView.PulseCount(3f, 0.2f, 0.9f));
            Assert.AreEqual(1, MenuButtonHighlightView.PulseCount(0.1f, 0f, 1f));
        }
    }
}
