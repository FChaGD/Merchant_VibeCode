using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>정보·지식 탭 규칙(설계 159 §4.2·§4.3)과 표 검사(§4.5).</summary>
    public class JournalTests
    {
        private static readonly IReadOnlyList<JournalKeyword> NoKeywords = Array.Empty<JournalKeyword>();
        private JournalTable table;
        private HashSet<string> met;

        [SetUp]
        public void SetUp()
        {
            met = new HashSet<string>();
            table = new JournalTable();
            table.Categories.Add(new JournalCategoryRow { Id = "keyword", Tab = JournalTab.Info, Order = 2, Name = "키워드" });
            table.Categories.Add(new JournalCategoryRow { Id = "person", Tab = JournalTab.Info, Order = 1, Name = "캐릭터" });
            table.Categories.Add(new JournalCategoryRow { Id = "basic", Tab = JournalTab.Knowledge, Order = 1, Name = "기본 지식" });
            table.Entries.Add(new JournalEntryRow { Id = "ifine", Category = "person", Order = 1 });
            table.Entries.Add(new JournalEntryRow { Id = "move", Category = "basic", Order = 1 });
            Line("t2", "ifine", JournalLineKind.Title, 2, "seen:B", "이피네");
            Line("t1", "ifine", JournalLineKind.Title, 1, "seen:A", "의문의 여자");
            Line("f1", "ifine", JournalLineKind.Flavor, 1, "seen:A", "소개1");
            Line("b2", "ifine", JournalLineKind.Body, 2, "seen:C", "설정2");
            Line("b1", "ifine", JournalLineKind.Body, 1, "seen:B", "설정1");
            Line("m1", "move", JournalLineKind.Title, 1, "seen:A", "이동");
            Line("m2", "move", JournalLineKind.Body, 1, "", "설명");
            Line("k1", "keyword:lost", JournalLineKind.Body, 1, "seen:K", "들은 내용");
        }

        private void Line(string id, string entry, JournalLineKind kind, int order, string condition, string text) =>
            table.Lines.Add(new JournalLineRow { Id = id, Entry = entry, Kind = kind, Order = order, Condition = condition, Text = text });

        private IReadOnlyList<JournalSection> Resolve(JournalTab tab, IReadOnlyList<JournalKeyword> keywords = null) => JournalResolver.Resolve(table, tab, met.Contains, keywords ?? NoKeywords);

        [Test]
        public void NothingMet_ShowsNoSections()
        {
            Assert.IsEmpty(Resolve(JournalTab.Info));
            Assert.IsEmpty(Resolve(JournalTab.Knowledge));
        }

        [Test]
        public void LaterTitle_ReplacesEarlier_AndBodyShowsOnlyMetLines()
        {
            met.Add("seen:A");
            var entry = Resolve(JournalTab.Info).Single().Entries.Single();
            Assert.AreEqual("의문의 여자", entry.Title);
            Assert.AreEqual("소개1", entry.Flavor);
            Assert.IsEmpty(entry.Body);

            met.Add("seen:B");
            met.Add("seen:C");
            entry = Resolve(JournalTab.Info).Single().Entries.Single();
            Assert.AreEqual("이피네", entry.Title);
            Assert.AreEqual("소개1", entry.Flavor);
            CollectionAssert.AreEqual(new[] { "설정1", "설정2" }, entry.Body);
        }

        [Test]
        public void BodyAlone_DoesNotRevealEntry()
        {
            met.Add("seen:C");
            Assert.IsEmpty(Resolve(JournalTab.Info));
        }

        [Test]
        public void BlankCondition_ShowsWithEntry()
        {
            met.Add("seen:A");
            CollectionAssert.AreEqual(new[] { "설명" }, Resolve(JournalTab.Knowledge).Single().Entries.Single().Body);
        }

        [Test]
        public void Keywords_ShowAskees_AndSummaryAfterHearing()
        {
            var keywords = new[] { new JournalKeyword("lost", "일행?", new[] { "이피네", "전사" }) };
            var section = Resolve(JournalTab.Info, keywords).Single();
            Assert.AreEqual("키워드", section.Name);
            Assert.AreEqual("일행?", section.Entries[0].Title);
            Assert.AreEqual("물어볼 상대: 이피네, 전사", section.Entries[0].Hint);
            Assert.IsEmpty(section.Entries[0].Body);
            met.Add("seen:K");
            CollectionAssert.AreEqual(new[] { "들은 내용" }, Resolve(JournalTab.Info, keywords).Single().Entries[0].Body);
        }

        [Test]
        public void Tracker_ReportsNewOrChangedText_NotRemovalOrAskees()
        {
            var tracker = new JournalChangeTracker();
            Assert.IsFalse(tracker.Update(Resolve(JournalTab.Info)));
            met.Add("seen:A");
            Assert.IsTrue(tracker.Update(Resolve(JournalTab.Info)), "항목 추가");
            Assert.IsFalse(tracker.Update(Resolve(JournalTab.Info)), "그대로");
            met.Add("seen:B");
            Assert.IsTrue(tracker.Update(Resolve(JournalTab.Info)), "제목 변경·설명 추가");

            Assert.IsTrue(tracker.Update(Resolve(JournalTab.Info, new[] { new JournalKeyword("lost", "일행?", new[] { "이피네" }) })), "키워드 획득");
            var both = new[] { new JournalKeyword("lost", "일행?", new[] { "이피네", "전사" }) };
            Assert.IsFalse(tracker.Update(Resolve(JournalTab.Info, both)), "물어볼 상대만 늘어남");
            met.Add("seen:K");
            Assert.IsTrue(tracker.Update(Resolve(JournalTab.Info, both)), "키워드를 들음");
            Assert.IsFalse(tracker.Update(Resolve(JournalTab.Info)), "키워드가 사라지기만 함");
            met.Clear();
            Assert.IsFalse(tracker.Update(Resolve(JournalTab.Info)), "새 게임 초기화");
        }

        [Test]
        public void Tracker_KeepsUnseenUntilSeen_AndDropsRemovedEntries()
        {
            var tracker = new JournalChangeTracker();
            var keyword = new[] { new JournalKeyword("lost", "일행?", new[] { "이피네" }) };
            met.Add("seen:A");
            tracker.Update(Resolve(JournalTab.Info, keyword));
            Assert.IsTrue(tracker.IsUnseen("ifine") && tracker.IsUnseen("keyword:lost"));

            tracker.MarkSeen("ifine");
            tracker.Update(Resolve(JournalTab.Info, keyword));
            Assert.IsFalse(tracker.IsUnseen("ifine"), "본 뒤에 바뀐 것이 없으면 다시 표시하지 않는다");
            met.Add("seen:B");
            tracker.Update(Resolve(JournalTab.Info, keyword));
            Assert.IsTrue(tracker.IsUnseen("ifine"), "본 항목이라도 바뀌면 다시 표시한다");

            tracker.MarkSeen("ifine");
            Assert.IsTrue(tracker.HasUnseen);
            tracker.Update(Resolve(JournalTab.Info));
            Assert.IsFalse(tracker.HasUnseen, "사라진 키워드의 표시는 남지 않는다");
        }

        [Test]
        public void KeywordSource_FollowsTalkState_InAcquiredOrder()
        {
            var state = new PlayerTalkState();
            state.AddKeyword("b", KeywordScope.Special, "ifine");
            state.AddKeyword("a", KeywordScope.Common, null);
            var both = new[] { new TalkTarget("ifine", "이피네"), new TalkTarget("w", "전사") };

            var held = JournalKeywordSource.Collect(both, state, id => id == "a" ? "공용" : null);
            CollectionAssert.AreEqual(new[] { "b", "공용" }, held.Select(k => k.Name).ToList());
            CollectionAssert.AreEqual(new[] { "이피네", "전사" }, held[1].Askees);

            CollectionAssert.AreEqual(new[] { "a" }, JournalKeywordSource.Collect(new[] { both[1] }, state, _ => null).Select(k => k.Id).ToList(), "일행에서 빠진 인물의 키워드는 빠진다");
            state.RemoveKeyword("b", "ifine");
            CollectionAssert.AreEqual(new[] { "a" }, JournalKeywordSource.Collect(both, state, _ => null).Select(k => k.Id).ToList());
        }

        [Test]
        public void Select_KeepsLast_OrFallsBackToFirst()
        {
            met.Add("seen:A");
            var sections = Resolve(JournalTab.Info, new[] { new JournalKeyword("lost", "일행?", new[] { "이피네" }) });
            Assert.AreEqual("ifine", JournalResolver.Select(sections, null).Id);
            Assert.AreEqual("keyword:lost", JournalResolver.Select(sections, "keyword:lost").Id);
            Assert.AreEqual("ifine", JournalResolver.Select(sections, "keyword:gone").Id);
            Assert.IsNull(JournalResolver.Select(Array.Empty<JournalSection>(), "ifine"));
        }

        [Test]
        public void Validator_AcceptsTable_AndReportsMistakes()
        {
            Assert.DoesNotThrow(() => JournalTableValidator.Validate(table));

            table.Entries.Add(new JournalEntryRow { Id = "ghost", Category = "none", Order = 1 });
            Line("t1", "nowhere", JournalLineKind.Title, 1, "", "");
            Line("p", "move", JournalLineKind.Body, 1, "progress:0-10", "x");
            Line("kt", "keyword:lost", JournalLineKind.Title, 1, "seen:K", "x");
            var message = Assert.Throws<FormatException>(() => JournalTableValidator.Validate(table)).Message;
            StringAssert.Contains("분류 'none'가 없다", message);
            StringAssert.Contains("Title 줄이 없어", message);
            StringAssert.Contains("줄 Id 't1'가 중복", message);
            StringAssert.Contains("항목 'nowhere'가 없다", message);
            StringAssert.Contains("문장이 없다", message);
            StringAssert.Contains("처음부터 보인다", message);
            StringAssert.Contains("조건 'progress'는 장소가 없어", message);
            StringAssert.Contains("키워드 항목에는 Body만", message);
        }
    }
}
