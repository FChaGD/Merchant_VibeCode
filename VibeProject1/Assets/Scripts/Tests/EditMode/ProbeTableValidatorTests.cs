using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>정탐 표·대본 검사(설계 177 §2.5).</summary>
    public class ProbeTableValidatorTests
    {
        private static ProbeTable Valid()
        {
            var table = ProbeTestTable.Create();
            table.Stages.Add(new ProbeStageRow { Id = "GS", ProbeId = "G", Order = 1, SummaryNode = "sum1" });
            ProbeTestTable.Statement(table, "GA", "GS", 1, "a");
            foreach (var p in table.Probes) { p.PersonId ??= ""; p.Keyword ??= ""; }
            return table;
        }

        private static void AssertError(List<string> errors, string part)
            => Assert.IsTrue(errors.Exists(e => e.Contains(part)), $"'{part}' 오류가 없다:\n{string.Join("\n", errors)}");

        private static List<string> Content(ProbeTable table, string extraYarn = "")
        {
            var yarn = $"title: {ProbeDirector.NoReactionNode}\n---\n...\n===\n" + extraYarn;
            foreach (var title in new[] { "exit", "sum1", "sum2", "a", "b", "c", "d" })
                if (!extraYarn.Contains($"title: {title}\n")) yarn += $"title: {title}\n---\n...\n===\n";
            return ProbeTableValidator.CheckContent(table, YarnSourceScanner.Scan(yarn), new ProbeContentRules { PersonExists = _ => true, CityExists = _ => true, KeywordExists = _ => true });
        }

        [Test]
        public void ValidTable_HasNoErrors()
        {
            CollectionAssert.IsEmpty(ProbeTableValidator.CheckTable(Valid()));
            CollectionAssert.IsEmpty(Content(Valid()));
        }

        [Test]
        public void GenericProbe_MustBeExactlyOne()
        {
            var table = Valid();
            table.Probes.RemoveAll(p => p.Id == "G");
            AssertError(ProbeTableValidator.CheckTable(table), "범용 대본");
        }

        [Test]
        public void SameTopicTwice_IsError()
        {
            var table = Valid();
            table.Probes.Add(new ProbeRow { Id = "P2", PersonId = "keeper", Topic = ProbeTopic.Geography, Keyword = "", ExitNode = "exit" });
            AssertError(ProbeTableValidator.CheckTable(table), "같은 상대·주제·키워드");
        }

        [Test]
        public void StageWithOnlyHiddenStatements_IsError()
        {
            var table = Valid();
            table.Statements.Find(s => s.Id == "D").Hidden = true;
            AssertError(ProbeTableValidator.CheckTable(table), "처음부터 보이는 대사");
        }

        [Test]
        public void RuleTargets_AreChecked()
        {
            var table = Valid();
            ProbeTestTable.Rule(table, "R1", ProbeRuleEffect.Next, "S1", null, ProbeStat.Will, 10);      // 자기 단계
            ProbeTestTable.Rule(table, "R2", ProbeRuleEffect.Reveal, "A", null, ProbeStat.Will, 10);     // 이미 보이는 대사
            ProbeTestTable.Rule(table, "R3", ProbeRuleEffect.Swap, "A", null, ProbeStat.Will, 10);       // 바꿀 노드 없음
            ProbeTestTable.Rule(table, "R4", ProbeRuleEffect.Reveal, "D", null, ProbeStat.Will, 10);     // 다른 단계 대사
            var errors = ProbeTableValidator.CheckTable(table);
            foreach (var part in new[] { "같은 정탐의 다른 단계", "숨은 대사가 아니다", "바꿀 Node", "같은 단계의 대사" }) AssertError(errors, part);
        }

        [Test]
        public void MoneyOffer_OnlyForMoneyAction_AndMoneyCannotTalk()
        {
            var table = Valid();
            ProbeTestTable.Reaction(table, ProbeAction.Persuade, "x", offer: ProbeReactionRow.MoneyOffer);
            ProbeTestTable.Reaction(table, ProbeAction.Money, "x", offer: ProbeReactionRow.TalkOffer);
            var errors = ProbeTableValidator.CheckTable(table);
            AssertError(errors, "금전 제시로만");
            AssertError(errors, "말로만 할 수 없다");
        }

        [Test]
        public void RepeatedNode_CannotGrantOrJump()
        {
            AssertError(Content(Valid(), "title: a\n---\n<<gold 5>>\n===\n"), "<<gold>>");
            AssertError(Content(Valid(), "title: a\n---\n<<jump b>>\n===\n"), "<<jump>>");
        }

        [Test]
        public void ProbeCommands_OnlyInReactionNodes()
        {
            AssertError(Content(Valid(), "title: a\n---\n<<probe_accept>>\n===\n"), "반응 노드에서만");
            var table = Valid();
            ProbeTestTable.Reaction(table, ProbeAction.Refute, "r").HasLower = false;
            CollectionAssert.IsEmpty(Content(table, "title: r\n---\n<<probe_lower 5>>\n===\n"));
            AssertError(Content(table, "title: r\n---\n...\n===\n"), "표의 Lower가 비었는데");
            AssertError(Content(table, "title: r\n---\n<<probe_lower -5>>\n===\n"), "형식이 아니다");
            table.Reactions[0].HasLower = true;
            AssertError(Content(table, "title: r\n---\n<<probe_lower 5>>\n===\n"), "함께 적었다");
        }

        [Test]
        public void SameContactTwiceInCity_IsError()
        {
            var table = Valid();
            table.Contacts.Add(new ProbeContactRow { PersonId = "keeper", CityId = 1 });
            table.Contacts.Add(new ProbeContactRow { PersonId = "keeper", CityId = 2 });
            CollectionAssert.IsEmpty(ProbeTableValidator.CheckTable(table));
            table.Contacts.Add(new ProbeContactRow { PersonId = "keeper", CityId = 1 });
            AssertError(ProbeTableValidator.CheckTable(table), "두 번 적혔다");
        }

        [Test]
        public void RuleNode_MayGrant_ButNotBeReused()
        {
            var table = Valid();
            ProbeTestTable.Rule(table, "R", ProbeRuleEffect.Next, "S2", "win", ProbeStat.Will, 10);
            CollectionAssert.IsEmpty(Content(table, "title: win\n---\n<<gold 5>>\n===\n"));
            AssertError(Content(table, "title: win\n---\n<<jump a>>\n===\n"), "<<jump>>");
            table.Rules[0].Node = "a";
            AssertError(Content(table), "한 번만 나와야");
        }
    }
}
