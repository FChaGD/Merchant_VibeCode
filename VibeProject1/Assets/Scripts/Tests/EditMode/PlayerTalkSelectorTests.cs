using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public class PlayerTalkSelectorTests
    {
        private sealed class Catalog : IKeywordCatalogReader
        {
            private readonly Dictionary<string, KeywordEntry> map = new();
            public Catalog(params (string id, string name)[] items) { foreach (var (id, name) in items) map[id] = new KeywordEntry { Id = id, Name = name }; }
            public IReadOnlyList<KeywordEntry> Keywords => map.Values.ToList();
            public bool TryGetKeyword(string id, out KeywordEntry entry) => map.TryGetValue(id ?? "", out entry);
        }

        private static DialogueEntry D(string id, DialogueOccurrence o, string speaker = "x", string keyword = "", string repeatOf = "", string cond = null)
            => new()
            {
                Id = id, YarnNode = id, Occurrence = o, Weight = 100, Keyword = keyword, RepeatOf = repeatOf,
                Speakers = string.IsNullOrEmpty(speaker) ? new List<string>() : new List<string> { speaker },
                Conditions = EncounterConditionParser.Parse(cond),
            };

        private static PlayerTalkPickInputs In(List<DialogueEntry> table, EncounterHistory h = null, PlayerTalkState s = null)
        {
            h ??= new EncounterHistory();
            return new PlayerTalkPickInputs
            {
                Dialogues = table,
                History = h,
                State = s ?? new PlayerTalkState(),
                Conditions = EncounterConditionRegistry.CreateDefault(),
                Context = new EncounterConditionContext(default, false, 0, 0, 0, 0, 0f, h),
                Random01 = () => 0f,
            };
        }

        private static readonly DialogueEntry PhKeyword = D("ph_kw", DialogueOccurrence.TalkKeyword, speaker: "");
        private static readonly DialogueEntry PhRepeat = D("ph_rep", DialogueOccurrence.TalkRepeat, speaker: "");

        [Test]
        public void Targets_CrewThenCompanions_NoDuplicate()
        {
            var crew = new[] { new CrewMember("w", "전사"), new CrewMember("i", "이피네") };
            var targets = PlayerTalkSelector.Targets(crew, new[] { "p", "i" }, id => id == "p" ? "인물" : null);
            CollectionAssert.AreEqual(new[] { "w", "i", "p" }, targets.Select(t => t.Id).ToList());
            Assert.AreEqual("인물", targets[2].Name);
        }

        [Test]
        public void Targets_Empty()
        {
            Assert.IsEmpty(PlayerTalkSelector.Targets(Array.Empty<CrewMember>(), Array.Empty<string>(), _ => null));
        }

        [Test]
        public void Topics_TalkFirst_UnheardThenHeard_ByOrder()
        {
            var s = new PlayerTalkState();
            s.AddKeyword("a", KeywordScope.Common, null);
            s.AddKeyword("b", KeywordScope.Common, null);
            s.AddKeyword("c", KeywordScope.Special, "x");
            var h = new EncounterHistory();
            h.RecordCompleted(PlayerTalkSelector.KeywordRecordId("a", "x"));
            var topics = PlayerTalkSelector.Topics("x", s, new Catalog(("a", "A"), ("b", "B"), ("c", "C")), h);
            CollectionAssert.AreEqual(new string[] { null, "b", "c", "a" }, topics.Select(t => t.KeywordId).ToList());
            CollectionAssert.AreEqual(new[] { false, false, false, true }, topics.Select(t => t.Heard).ToList());
            Assert.AreEqual("A", topics[3].Name);
        }

        [Test]
        public void Talk_TopConfirmedUnheard_PicksIt()
        {
            var s = new PlayerTalkState();
            s.AddConfirmed("x", "conf", 1, TalkConfirmMode.Sort);
            var table = new List<DialogueEntry> { D("conf", DialogueOccurrence.TalkConfirmed), D("rnd", DialogueOccurrence.Talk), PhRepeat };
            var pick = PlayerTalkSelector.PickTalk("x", In(table, s: s));
            Assert.AreEqual("conf", pick.Entry.Id);
            CollectionAssert.AreEqual(new[] { "conf" }, pick.RecordIds.ToList());
        }

        [Test]
        public void Talk_TopConfirmedHeardThisTrip_PicksItsRepeat()
        {
            var s = new PlayerTalkState();
            s.AddConfirmed("x", "conf", 1, TalkConfirmMode.Sort);
            var h = new EncounterHistory();
            h.RecordCompleted("conf");
            var table = new List<DialogueEntry> { D("conf", DialogueOccurrence.TalkConfirmed), D("rnd", DialogueOccurrence.Talk), D("conf_rep", DialogueOccurrence.TalkRepeat, repeatOf: "conf"), PhRepeat };
            var pick = PlayerTalkSelector.PickTalk("x", In(table, h, s));
            Assert.AreEqual("conf_rep", pick.Entry.Id);
            Assert.IsEmpty(pick.RecordIds);
        }

        [Test]
        public void Talk_TopConfirmedMissingRow_FallsToRandom()
        {
            var s = new PlayerTalkState();
            s.AddConfirmed("x", "missing", 1, TalkConfirmMode.Sort);
            var table = new List<DialogueEntry> { D("rnd", DialogueOccurrence.Talk), PhRepeat };
            Assert.AreEqual("rnd", PlayerTalkSelector.PickTalk("x", In(table, s: s)).Entry.Id);

            var s2 = new PlayerTalkState();
            s2.AddConfirmed("x", "blocked", 1, TalkConfirmMode.Sort);
            var table2 = new List<DialogueEntry> { D("blocked", DialogueOccurrence.TalkConfirmed, cond: "flag:never"), D("rnd", DialogueOccurrence.Talk), PhRepeat };
            Assert.AreEqual("rnd", PlayerTalkSelector.PickTalk("x", In(table2, s: s2)).Entry.Id);

            // 다른 대상의 확정 대화(대본 실수)는 재생하지 않는다 - 확정 대화의 대상은 1명(설계 145 §2.1).
            var s3 = new PlayerTalkState();
            s3.AddConfirmed("x", "other", 1, TalkConfirmMode.Sort);
            var table3 = new List<DialogueEntry> { D("other", DialogueOccurrence.TalkConfirmed, speaker: "y"), D("rnd", DialogueOccurrence.Talk), PhRepeat };
            Assert.AreEqual("rnd", PlayerTalkSelector.PickTalk("x", In(table3, s: s3)).Entry.Id);
        }

        [Test]
        public void Talk_NoConfirmed_PicksUnheardRandom_OwnOnly()
        {
            var h = new EncounterHistory();
            h.RecordCompleted("r1");
            var table = new List<DialogueEntry> { D("r1", DialogueOccurrence.Talk), D("other", DialogueOccurrence.Talk, speaker: "y"), D("r2", DialogueOccurrence.Talk), PhRepeat };
            var pick = PlayerTalkSelector.PickTalk("x", In(table, h));
            Assert.AreEqual("r2", pick.Entry.Id);
            CollectionAssert.AreEqual(new[] { "r2" }, pick.RecordIds.ToList());
        }

        [Test]
        public void Talk_AllRandomHeard_PicksCharacterRepeat_ThenPlaceholder()
        {
            var h = new EncounterHistory();
            h.RecordCompleted("r1");
            var table = new List<DialogueEntry> { D("r1", DialogueOccurrence.Talk), D("x_rep", DialogueOccurrence.TalkRepeat), PhRepeat };
            Assert.AreEqual("x_rep", PlayerTalkSelector.PickTalk("x", In(table, h)).Entry.Id);
            Assert.AreEqual("ph_rep", PlayerTalkSelector.PickTalk("y", In(table, h)).Entry.Id);
        }

        [Test]
        public void Talk_NothingAtAll_ReturnsNull()
        {
            Assert.IsNull(PlayerTalkSelector.PickTalk("x", In(new List<DialogueEntry>())));
        }

        [Test]
        public void Keyword_Unheard_ReactionOrder()
        {
            var own = D("k_x", DialogueOccurrence.TalkKeyword, keyword: "k");
            var anyone = D("k_any", DialogueOccurrence.TalkKeyword, speaker: "", keyword: "k");
            var full = new List<DialogueEntry> { anyone, own, PhKeyword };
            var pick = PlayerTalkSelector.PickKeyword("x", "k", In(full));
            Assert.AreEqual("k_x", pick.Entry.Id);
            CollectionAssert.AreEqual(new[] { "k_x", PlayerTalkSelector.KeywordRecordId("k", "x") }, pick.RecordIds.ToList());
            Assert.AreEqual("k_any", PlayerTalkSelector.PickKeyword("y", "k", In(full)).Entry.Id);
            var pick2 = PlayerTalkSelector.PickKeyword("y", "k", In(new List<DialogueEntry> { own, PhKeyword }));
            Assert.AreEqual("ph_kw", pick2.Entry.Id);
            CollectionAssert.Contains(pick2.RecordIds.ToList(), "talkkw:k@y");
        }

        [Test]
        public void Keyword_Heard_RepeatStages()
        {
            var h = new EncounterHistory();
            h.RecordCompleted(PlayerTalkSelector.KeywordRecordId("k", "x"));
            var s1 = D("s1", DialogueOccurrence.TalkRepeat, repeatOf: "k");
            var s1Any = D("s1any", DialogueOccurrence.TalkRepeat, speaker: "", repeatOf: "k");
            var s2 = D("s2", DialogueOccurrence.TalkRepeat);
            var t = new List<DialogueEntry> { D("k_x", DialogueOccurrence.TalkKeyword, keyword: "k"), PhRepeat, s2, s1Any, s1 };
            Assert.AreEqual("s1", PlayerTalkSelector.PickKeyword("x", "k", In(t, h)).Entry.Id);
            t.Remove(s1);
            Assert.AreEqual("s1any", PlayerTalkSelector.PickKeyword("x", "k", In(t, h)).Entry.Id);
            t.Remove(s1Any);
            Assert.AreEqual("s2", PlayerTalkSelector.PickKeyword("x", "k", In(t, h)).Entry.Id);
            t.Remove(s2);
            var last = PlayerTalkSelector.PickKeyword("x", "k", In(t, h));
            Assert.AreEqual("ph_rep", last.Entry.Id);
            Assert.IsEmpty(last.RecordIds);
        }

        [Test]
        public void Repeat_ConditionFailRow_Skipped()
        {
            var h = new EncounterHistory();
            h.RecordCompleted("r1");
            var table = new List<DialogueEntry> { D("r1", DialogueOccurrence.Talk), D("x_rep", DialogueOccurrence.TalkRepeat, cond: "flag:never"), PhRepeat };
            Assert.AreEqual("ph_rep", PlayerTalkSelector.PickTalk("x", In(table, h)).Entry.Id);
        }
    }
}
