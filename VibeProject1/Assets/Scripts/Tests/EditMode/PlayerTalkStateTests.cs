using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public class PlayerTalkStateTests
    {
        private static string Top(PlayerTalkState s, string target) => s.TryGetTopConfirmed(target, out var id) ? id : null;
        private static List<string> Keys(PlayerTalkState s, string target) => s.KeywordsOf(target).Select(k => k.KeywordId).ToList();

        [Test]
        public void Confirm_Replace_RemovesEqualOrLowerOnly()
        {
            var s = new PlayerTalkState();
            s.AddConfirmed("x", "a", 2, TalkConfirmMode.Sort);
            s.AddConfirmed("x", "b", 5, TalkConfirmMode.Sort);
            s.AddConfirmed("x", "c", 3, TalkConfirmMode.Replace);
            CollectionAssert.AreEquivalent(new[] { "a", "c" }, s.ConfirmedOf("x").ToList());
            Assert.AreEqual("a", Top(s, "x"));
        }

        [Test]
        public void Confirm_Replace_RemovesSamePriority()
        {
            var s = new PlayerTalkState();
            s.AddConfirmed("x", "a", 3, TalkConfirmMode.Sort);
            s.AddConfirmed("x", "c", 3, TalkConfirmMode.Replace);
            CollectionAssert.AreEqual(new[] { "c" }, s.ConfirmedOf("x").ToList());
        }

        [Test]
        public void Confirm_Sort_KeepsAll_LowerValueOnTop()
        {
            var s = new PlayerTalkState();
            s.AddConfirmed("x", "a", 5, TalkConfirmMode.Sort);
            s.AddConfirmed("x", "b", 2, TalkConfirmMode.Sort);
            Assert.AreEqual(2, s.ConfirmedOf("x").Count);
            Assert.AreEqual("b", Top(s, "x"));
        }

        [Test]
        public void Confirm_SamePriority_LaterWins()
        {
            var s = new PlayerTalkState();
            s.AddConfirmed("x", "a", 3, TalkConfirmMode.Sort);
            s.AddConfirmed("x", "b", 3, TalkConfirmMode.Sort);
            Assert.AreEqual("b", Top(s, "x"));
        }

        [Test]
        public void Confirm_ReAddSameDialogue_Replaces()
        {
            var s = new PlayerTalkState();
            s.AddConfirmed("x", "a", 3, TalkConfirmMode.Sort);
            s.AddConfirmed("x", "b", 1, TalkConfirmMode.Sort);
            s.AddConfirmed("x", "a", 1, TalkConfirmMode.Sort);
            Assert.AreEqual(2, s.ConfirmedOf("x").Count);
            Assert.AreEqual("a", Top(s, "x"));
        }

        [Test]
        public void Confirm_Remove_MissingIgnored_PerTarget()
        {
            var s = new PlayerTalkState();
            s.AddConfirmed("x", "a", 1, TalkConfirmMode.Sort);
            s.RemoveConfirmed("x", "zzz");
            s.RemoveConfirmed("y", "a");
            Assert.AreEqual("a", Top(s, "x"));
            s.RemoveConfirmed("x", "a");
            Assert.IsNull(Top(s, "x"));
            Assert.IsNull(Top(s, "nobody"));
        }

        [Test]
        public void Common_VisibleToLaterTarget()
        {
            var s = new PlayerTalkState();
            s.AddKeyword("k", KeywordScope.Common, null);
            CollectionAssert.AreEqual(new[] { "k" }, Keys(s, "joined_later"));
        }

        [Test]
        public void Common_RemoveOneTarget_ThenReAddRestores()
        {
            var s = new PlayerTalkState();
            s.AddKeyword("k", KeywordScope.Common, null);
            var order = s.KeywordsOf("x")[0].Order;
            s.RemoveKeyword("k", "x");
            Assert.IsEmpty(Keys(s, "x"));
            CollectionAssert.AreEqual(new[] { "k" }, Keys(s, "y"));
            s.AddKeyword("k", KeywordScope.Common, "x");
            CollectionAssert.AreEqual(new[] { "k" }, Keys(s, "x"));
            Assert.AreEqual(order, s.KeywordsOf("x")[0].Order);
        }

        [Test]
        public void RemoveAll_ClearsCommonAndSpecial()
        {
            var s = new PlayerTalkState();
            s.AddKeyword("c", KeywordScope.Common, null);
            s.AddKeyword("sp", KeywordScope.Special, "x");
            s.AddKeyword("sp", KeywordScope.Special, "y");
            s.RemoveKeyword("c", null);
            s.RemoveKeyword("sp", null);
            Assert.IsEmpty(Keys(s, "x"));
            Assert.IsEmpty(Keys(s, "y"));
        }

        [Test]
        public void Special_OnlyTarget()
        {
            var s = new PlayerTalkState();
            s.AddKeyword("sp", KeywordScope.Special, "x");
            CollectionAssert.AreEqual(new[] { "sp" }, Keys(s, "x"));
            Assert.IsEmpty(Keys(s, "y"));
        }

        [Test]
        public void Special_WithoutTarget_Ignored()
        {
            var s = new PlayerTalkState();
            Assert.IsFalse(s.AddKeyword("sp", KeywordScope.Special, null));
            Assert.IsEmpty(Keys(s, "x"));
        }

        [Test]
        public void Order_IncreasesPerGrant_ReGrantKeepsOrder()
        {
            var s = new PlayerTalkState();
            s.AddKeyword("b", KeywordScope.Special, "x");
            s.AddKeyword("a", KeywordScope.Common, null);
            s.AddKeyword("b", KeywordScope.Special, "x");
            CollectionAssert.AreEqual(new[] { "b", "a" }, Keys(s, "x"));
        }

        [Test]
        public void Companion_JoinOrder_AndLeave()
        {
            var s = new PlayerTalkState();
            s.SetCompanion("p2", true);
            s.SetCompanion("p1", true);
            s.SetCompanion("p2", true);
            CollectionAssert.AreEqual(new[] { "p2", "p1" }, s.Companions.ToList());
            s.SetCompanion("p2", false);
            Assert.IsFalse(s.IsCompanion("p2"));
            CollectionAssert.AreEqual(new[] { "p1" }, s.Companions.ToList());
        }

        [Test]
        public void Changed_RaisedOnEveryMutation_AndClearResets()
        {
            var s = new PlayerTalkState();
            var count = 0;
            s.Changed += () => count++;
            s.AddKeyword("k", KeywordScope.Common, null);
            s.RemoveKeyword("k", null);
            s.AddConfirmed("x", "a", 1, TalkConfirmMode.Sort);
            s.RemoveConfirmed("x", "a");
            s.SetCompanion("p", true);
            s.SetCompanion("p", false);
            s.SetCompanion("p", true);
            s.Clear();
            Assert.AreEqual(8, count);
            Assert.IsEmpty(s.Companions);
            Assert.IsEmpty(Keys(s, "x"));
        }
    }
}
