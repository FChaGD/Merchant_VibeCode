using System.Collections.Generic;

namespace Game.Core.Tests
{
    /// <summary>정탐 테스트용 표 - 단계 2개, 1단계는 대사 3개(가운데는 숨음).</summary>
    internal static class ProbeTestTable
    {
        public static ProbeTable Create()
        {
            var table = new ProbeTable();
            table.Probes.Add(new ProbeRow { Id = "P", PersonId = "keeper", Topic = ProbeTopic.Geography, ExitNode = "exit", Stats = new[] { 50, 50, 50, 50, 50 } });
            table.Probes.Add(new ProbeRow { Id = "G", Topic = ProbeTopic.Keyword, ExitNode = "exit", Stats = new[] { 50, 50, 50, 50, 50 } });
            // 표 순서와 Order가 다르다 - 첫 단계는 Order로 정한다.
            table.Stages.Add(new ProbeStageRow { Id = "S2", ProbeId = "P", Order = 2, SummaryNode = "sum2" });
            table.Stages.Add(new ProbeStageRow { Id = "S1", ProbeId = "P", Order = 1, SummaryNode = "sum1", BlockedActions = new List<ProbeAction> { ProbeAction.Deceive } });
            Statement(table, "C", "S1", 3, "c");
            Statement(table, "A", "S1", 1, "a");
            Statement(table, "B", "S1", 2, "b", hidden: true);
            Statement(table, "D", "S2", 1, "d");
            return table;
        }

        public static void Statement(ProbeTable table, string id, string stage, int order, string node, bool hidden = false)
            => table.Statements.Add(new ProbeStatementRow { Id = id, StageId = stage, Order = order, Node = node, Hidden = hidden });

        public static ProbeReactionRow Reaction(ProbeTable table, ProbeAction action, string node, string statement = null, string offer = null, int minAmount = 0, int lower = 0, bool accept = false)
        {
            var row = new ProbeReactionRow { ProbeId = "P", StageId = statement != null ? "S1" : null, StatementId = statement, Action = action, Offer = offer, MinAmount = minAmount, Node = node, Lower = lower, HasLower = true, Accept = accept };
            table.Reactions.Add(row);
            return row;
        }

        public static void Rule(ProbeTable table, string id, ProbeRuleEffect effect, string target, string node, ProbeStat stat, int atMost)
            => table.Rules.Add(new ProbeRuleRow { Id = id, StageId = "S1", Effect = effect, Target = target, Node = node, When = new List<ProbeThreshold> { new() { Stat = stat, AtMost = atMost } } });
    }
}
