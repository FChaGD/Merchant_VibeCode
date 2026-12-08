using NUnit.Framework;

namespace Game.Core.Tests
{
    public class DialogueRowRulesTests
    {
        [Test]
        public void KeywordColumn_OnlyForTalkKeyword()
        {
            Assert.IsNull(DialogueRowRules.Check(DialogueOccurrence.TalkKeyword, "k", null, 1));
            Assert.IsNull(DialogueRowRules.Check(DialogueOccurrence.TalkKeyword, null, null, 0));
            Assert.IsNotNull(DialogueRowRules.Check(DialogueOccurrence.Talk, "k", null, 1));
            Assert.IsNotNull(DialogueRowRules.Check(DialogueOccurrence.TalkRepeat, "k", null, 1));
        }

        [Test]
        public void RepeatOfColumn_OnlyForTalkRepeat()
        {
            Assert.IsNull(DialogueRowRules.Check(DialogueOccurrence.TalkRepeat, null, "d", 1));
            Assert.IsNull(DialogueRowRules.Check(DialogueOccurrence.TalkRepeat, null, null, 0));
            Assert.IsNotNull(DialogueRowRules.Check(DialogueOccurrence.TalkConfirmed, null, "d", 1));
            Assert.IsNotNull(DialogueRowRules.Check(DialogueOccurrence.Fixed, null, "d", 0));
        }

        [Test]
        public void TalkAndConfirmed_NeedExactlyOneSpeaker()
        {
            Assert.IsNull(DialogueRowRules.Check(DialogueOccurrence.Talk, null, null, 1));
            Assert.IsNotNull(DialogueRowRules.Check(DialogueOccurrence.Talk, null, null, 0));
            Assert.IsNotNull(DialogueRowRules.Check(DialogueOccurrence.TalkConfirmed, null, null, 2));
            Assert.IsNotNull(DialogueRowRules.Check(DialogueOccurrence.TalkKeyword, null, null, 2));
            Assert.IsNotNull(DialogueRowRules.Check(DialogueOccurrence.TalkRepeat, null, null, 2));
        }
    }
}
