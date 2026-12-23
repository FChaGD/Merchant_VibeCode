using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public class PlayerTalkCommandsTests
    {
        private sealed class Sink : IAcquisitionNoticeSink
        {
            public readonly List<string> Texts = new();
            public void Add(string text) => Texts.Add(text);
        }

        private PlayerTalkState state;
        private Sink sink;
        private List<string> warnings;
        private PlayerTalkCommands commands;

        [SetUp]
        public void SetUp()
        {
            state = new PlayerTalkState();
            sink = new Sink();
            warnings = new List<string>();
            commands = new PlayerTalkCommands(
                () => state,
                () => new PartyMembership(state),
                id => id == "c" ? KeywordScope.Common : id == "s" ? KeywordScope.Special : (KeywordScope?)null,
                id => id == "ifine" ? "이피네" : null,
                id => id == "x" || id == "y" || id == "ifine",
                id => id == "a" || id == "b" || id == "c" ? "x" : null,
                () => sink,
                w => warnings.Add(w));
        }

        [Test]
        public void CompanionJoin_SetsCompanion_AndQueuesNotice()
        {
            commands.CompanionJoin("ifine");
            Assert.IsTrue(state.IsCompanion("ifine"));
            CollectionAssert.AreEqual(new[] { "'이피네' 합류" }, sink.Texts);
            commands.CompanionLeave("ifine");
            Assert.IsFalse(state.IsCompanion("ifine"));
            Assert.AreEqual(1, sink.Texts.Count);
        }

        [Test]
        public void CompanionJoin_UnknownPerson_Warns()
        {
            commands.CompanionJoin("ghost");
            Assert.IsFalse(state.IsCompanion("ghost"));
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void KeywordAdd_CommonAndSpecial()
        {
            commands.KeywordAdd("c");
            commands.KeywordAdd("s", "x");
            CollectionAssert.AreEqual(new[] { "c", "s" }, state.KeywordsOf("x").Select(k => k.KeywordId).ToList());
            CollectionAssert.AreEqual(new[] { "c" }, state.KeywordsOf("y").Select(k => k.KeywordId).ToList());
        }

        [Test]
        public void KeywordAdd_SpecialWithoutTarget_OrUnknown_Warns()
        {
            commands.KeywordAdd("s");
            commands.KeywordAdd("nope", "x");
            Assert.IsEmpty(state.KeywordsOf("x"));
            Assert.AreEqual(2, warnings.Count);
        }

        [Test]
        public void KeywordRemove_OneOrAll()
        {
            commands.KeywordAdd("c");
            commands.KeywordRemove("c", "x");
            Assert.IsEmpty(state.KeywordsOf("x"));
            Assert.IsNotEmpty(state.KeywordsOf("y"));
            commands.KeywordRemove("c");
            Assert.IsEmpty(state.KeywordsOf("y"));
        }

        [Test]
        public void ConfirmAdd_ModeNames_AndRemove()
        {
            commands.ConfirmAdd("x", "a", 2, "sort");
            commands.ConfirmAdd("x", "b", 2, "replace");
            CollectionAssert.AreEqual(new[] { "b" }, state.ConfirmedOf("x").ToList());
            commands.ConfirmAdd("x", "c", 1, "bogus");
            Assert.AreEqual(1, warnings.Count);
            commands.ConfirmRemove("x", "b");
            Assert.IsEmpty(state.ConfirmedOf("x"));
        }

        // 없는 Id는 경고 후 건너뛴다(설계 145 §5.1) - 확정 대화는 그 대화의 대상(화자)에게만 넣을 수 있다.
        [Test]
        public void UnknownIds_Warn_AndSkip()
        {
            commands.KeywordAdd("c", "ghost");
            commands.KeywordRemove("nope");
            commands.KeywordRemove("c", "ghost");
            commands.ConfirmAdd("x", "zz", 1, "sort");
            commands.ConfirmAdd("y", "a", 1, "sort");
            commands.ConfirmAdd("ghost", "a", 1, "sort");
            commands.ConfirmRemove("x", "zz");
            commands.CompanionLeave("ghost");
            Assert.AreEqual(8, warnings.Count);
            Assert.IsEmpty(state.KeywordsOf("x"));
            Assert.IsEmpty(state.ConfirmedOf("y"));
            Assert.IsEmpty(state.ConfirmedOf("ghost"));
        }

        [Test]
        public void IsValid_ChecksArgCountAndIds()
        {
            var rules = new PlayerTalkCommandRules
            {
                KeywordExists = id => id == "k",
                TargetExists = id => id == "x",
                ConfirmedSpeakerOf = id => id == "d" ? "x" : null,
                PersonExists = id => id == "ifine",
            };
            Assert.IsTrue(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.KeywordAdd, new List<string> { "k" }, rules));
            Assert.IsTrue(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.KeywordAdd, new List<string> { "k", "x" }, rules));
            Assert.IsFalse(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.KeywordAdd, new List<string> { "q" }, rules));
            Assert.IsFalse(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.KeywordAdd, new List<string>(), rules));
            Assert.IsTrue(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.ConfirmAdd, new List<string> { "x", "d", "1", "replace" }, rules));
            Assert.IsFalse(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.ConfirmAdd, new List<string> { "x", "d", "0", "replace" }, rules));
            Assert.IsFalse(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.ConfirmAdd, new List<string> { "x", "d", "1", "keep" }, rules));
            Assert.IsTrue(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.ConfirmRemove, new List<string> { "x", "d" }, rules));
            Assert.IsFalse(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.ConfirmAdd, new List<string> { "y", "d", "1", "replace" }, rules)); // 다른 대상의 확정 대화
            Assert.IsTrue(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.CompanionJoin, new List<string> { "ifine" }, rules));
            Assert.IsFalse(PlayerTalkCommands.IsValid(PlayerTalkCommandNames.CompanionLeave, new List<string> { "x" }, rules));
            Assert.IsTrue(PlayerTalkCommands.IsKnown("companion_join"));
            Assert.IsFalse(PlayerTalkCommands.IsKnown("join"));
        }
    }
}
