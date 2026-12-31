using System.Linq;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>정탐 규칙(설계 177 §2·§4).</summary>
    public class ProbeSessionTests
    {
        private ProbeTable table;
        private ProbeProgress progress;

        [SetUp]
        public void SetUp()
        {
            table = ProbeTestTable.Create();
            progress = new ProbeProgress();
        }

        private ProbeSession Session() => new(table, table.Probes[0], progress);

        [Test]
        public void Statements_FollowOrder_SkipHidden_ThenSummary_ThenRepeat()
        {
            var s = Session();
            Assert.AreEqual("a", s.CurrentNode);
            s.Advance();
            Assert.AreEqual("c", s.CurrentNode);
            s.Advance();
            Assert.IsTrue(s.IsSummary);
            Assert.AreEqual("sum1", s.CurrentNode);
            s.Advance();
            Assert.AreEqual("a", s.CurrentNode);
        }

        [Test]
        public void Back_StopsAtFirst_AndSummaryGoesToLastStatement()
        {
            var s = Session();
            Assert.IsFalse(s.CanGoBack);
            s.Back();
            Assert.AreEqual("a", s.CurrentNode);
            s.Advance();
            s.Advance();
            s.Back();
            Assert.AreEqual("c", s.CurrentNode);
            s.Back();
            Assert.AreEqual("a", s.CurrentNode);
        }

        [Test]
        public void PickReaction_PrefersStatement_ThenOffer()
        {
            var all = ProbeTestTable.Reaction(table, ProbeAction.Persuade, "all");
            Assert.AreSame(all, Session().PickReaction(ProbeAction.Persuade, ProbeOffer.Item("ring")));
            var allRing = ProbeTestTable.Reaction(table, ProbeAction.Persuade, "allRing", offer: "ring");
            Assert.AreSame(allRing, Session().PickReaction(ProbeAction.Persuade, ProbeOffer.Item("ring")));
            var here = ProbeTestTable.Reaction(table, ProbeAction.Persuade, "here", statement: "A");
            Assert.AreSame(here, Session().PickReaction(ProbeAction.Persuade, ProbeOffer.Item("ring")));
            var hereRing = ProbeTestTable.Reaction(table, ProbeAction.Persuade, "hereRing", statement: "A", offer: "ring");
            Assert.AreSame(hereRing, Session().PickReaction(ProbeAction.Persuade, ProbeOffer.Item("ring")));
            Assert.AreSame(here, Session().PickReaction(ProbeAction.Persuade, ProbeOffer.Talk));
            Assert.IsNull(Session().PickReaction(ProbeAction.Refute, ProbeOffer.Talk));
        }

        [Test]
        public void PickReaction_Money_UsesHighestSatisfiedAmount()
        {
            var ten = ProbeTestTable.Reaction(table, ProbeAction.Money, "ten", offer: "Dr", minAmount: 10);
            var fifty = ProbeTestTable.Reaction(table, ProbeAction.Money, "fifty", offer: "Dr", minAmount: 50);
            var thirty = ProbeTestTable.Reaction(table, ProbeAction.Money, "thirty", offer: "Dr", minAmount: 30);
            Assert.IsNull(Session().PickReaction(ProbeAction.Money, ProbeOffer.Money(9)));
            Assert.AreSame(ten, Session().PickReaction(ProbeAction.Money, ProbeOffer.Money(29)));
            Assert.AreSame(thirty, Session().PickReaction(ProbeAction.Money, ProbeOffer.Money(49)));
            Assert.AreSame(fifty, Session().PickReaction(ProbeAction.Money, ProbeOffer.Money(500)));
        }

        [Test]
        public void PickReaction_Summary_IsItsOwnStatement()
        {
            var summary = ProbeTestTable.Reaction(table, ProbeAction.Refute, "atSummary", statement: ProbeReactionRow.Summary);
            var s = Session();
            Assert.IsNull(s.PickReaction(ProbeAction.Refute, ProbeOffer.Talk));
            s.Advance();
            s.Advance();
            Assert.AreSame(summary, s.PickReaction(ProbeAction.Refute, ProbeOffer.Talk));
        }

        [Test]
        public void Lower_HitsPairedStat_AndStopsAtZero()
        {
            var s = Session();
            s.Lower(ProbeAction.Pressure, 70);
            Assert.AreEqual(0, s.StatOf(ProbeStat.Nerve));
            Assert.AreEqual(50, s.StatOf(ProbeStat.Greed));
        }

        [Test]
        public void Rules_FireOnce_InTableOrder_AndRevealKeepsPosition()
        {
            ProbeTestTable.Rule(table, "swap", ProbeRuleEffect.Swap, "C", "c2", ProbeStat.Will, 30);
            ProbeTestTable.Rule(table, "reveal", ProbeRuleEffect.Reveal, "B", "extra", ProbeStat.Will, 30);
            var s = Session();
            Assert.IsEmpty(s.TakeDueRules());
            s.Advance();
            s.Lower(ProbeAction.Persuade, 20);
            CollectionAssert.AreEqual(new[] { "swap", "reveal" }, s.TakeDueRules().Select(r => r.Id));
            Assert.AreEqual("c2", s.CurrentNode, "같은 대사에 머물고 노드만 바뀐다");
            Assert.IsEmpty(s.TakeDueRules());
            s.Back();
            Assert.AreEqual("b", s.CurrentNode);
        }

        [Test]
        public void Next_StopsChecking_MovesStage_AndCarriesStats()
        {
            ProbeTestTable.Rule(table, "next", ProbeRuleEffect.Next, "S2", "go", ProbeStat.Greed, 40);
            ProbeTestTable.Rule(table, "after", ProbeRuleEffect.Reveal, "B", "x", ProbeStat.Greed, 40);
            var s = Session();
            s.Lower(ProbeAction.Money, 10);
            CollectionAssert.AreEqual(new[] { "next" }, s.TakeDueRules().Select(r => r.Id));
            Assert.AreEqual("d", s.CurrentNode);
            Assert.AreEqual(40, s.StatOf(ProbeStat.Greed));
        }

        [Test]
        public void Reentry_KeepsStageStatsAndFiredRules_FromFirstStatement()
        {
            ProbeTestTable.Rule(table, "reveal", ProbeRuleEffect.Reveal, "B", null, ProbeStat.Will, 30);
            var s = Session();
            s.Lower(ProbeAction.Persuade, 30);
            s.TakeDueRules();
            s.Advance();
            var again = Session();
            Assert.AreEqual("a", again.CurrentNode);
            Assert.AreEqual(20, again.StatOf(ProbeStat.Will));
            again.Advance();
            Assert.AreEqual("b", again.CurrentNode);
            Assert.IsEmpty(again.TakeDueRules());
        }

        [Test]
        public void StatsStartFromRow_WithoutChangingTheTable()
        {
            Session().Lower(ProbeAction.Money, 10);
            Assert.AreEqual(50, table.Probes[0].Stats[0]);
        }

        [Test]
        public void Find_KeywordFallsBackToGeneric_OthersDoNot()
        {
            Assert.AreEqual("P", table.Find("keeper", ProbeTopic.Geography, null).Id);
            Assert.IsNull(table.Find("keeper", ProbeTopic.Rumor, null));
            Assert.AreEqual("G", table.Find("keeper", ProbeTopic.Keyword, "town").Id);
        }
    }
}
