using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>정탐 주제(기획 175 §3.6). 값은 표 이름과 같다.</summary>
    public enum ProbeTopic { Geography, Talent, Rumor, Keyword }

    /// <summary>정탐 행동. 순서는 낮추는 수치(ProbeStat)와 짝이다 - ProbeStats.LoweredBy.</summary>
    public enum ProbeAction { Money, Pressure, Persuade, Refute, Deceive }

    /// <summary>상대의 수치 - 물욕, 정신력, 의지, 신념, 침착함.</summary>
    public enum ProbeStat { Greed, Nerve, Will, Belief, Calm }

    public enum ProbeRuleEffect { Swap, Reveal, Next }

    /// <summary>행동과 수치의 짝(설계 177 §2.1)은 여기 한 곳에만 둔다.</summary>
    public static class ProbeStats
    {
        public const int Count = 5;
        public const int Min = 0;
        public const int Max = 100;

        public static ProbeStat LoweredBy(ProbeAction action) => (ProbeStat)(int)action;
    }

    /// <summary>주점에 나오는 대화 상대. 표 순서 = 화면 목록 순서.</summary>
    [Serializable]
    public sealed class ProbeContactRow
    {
        public string PersonId;
        public int CityId;
        public List<EncounterCondition> Conditions = new();
    }

    /// <summary>정탐 하나. 인물·키워드가 모두 빈 Keyword 행은 범용 대본이다.</summary>
    [Serializable]
    public sealed class ProbeRow
    {
        public string Id;
        public string PersonId;
        public ProbeTopic Topic;
        public string Keyword;
        public string ExitNode;
        /// <summary>수치 시작값 - ProbeStat 순서.</summary>
        public int[] Stats = new int[ProbeStats.Count];

        public bool IsGeneric => Topic == ProbeTopic.Keyword && string.IsNullOrEmpty(PersonId) && string.IsNullOrEmpty(Keyword);
    }

    [Serializable]
    public sealed class ProbeStageRow
    {
        public string Id;
        public string ProbeId;
        public int Order;
        public string SummaryNode;
        public List<ProbeAction> BlockedActions = new();
    }

    [Serializable]
    public sealed class ProbeStatementRow
    {
        public string Id;
        public string StageId;
        public int Order;
        public string Node;
        public bool Hidden;
    }

    /// <summary>행동의 반응. 빈칸(단계·대사·제시물) = 모두에 해당.</summary>
    [Serializable]
    public sealed class ProbeReactionRow
    {
        /// <summary>StatementId에 적는 정리 대사 표시.</summary>
        public const string Summary = "Summary";
        public const string TalkOffer = "Talk";
        public const string MoneyOffer = "Dr";

        public string ProbeId;
        public string StageId;
        public string StatementId;
        public ProbeAction Action;
        public string Offer;
        public int MinAmount;
        public string Node;
        /// <summary>낮출 값. HasLower가 false면 대본의 probe_lower가 정한다.</summary>
        public int Lower;
        public bool HasLower;
        public bool Accept;
    }

    [Serializable]
    public struct ProbeThreshold
    {
        public ProbeStat Stat;
        public int AtMost;
    }

    /// <summary>수치 도달 시 변화(설계 177 §2.3).</summary>
    [Serializable]
    public sealed class ProbeRuleRow
    {
        public string Id;
        public string StageId;
        public List<ProbeThreshold> When = new();
        public ProbeRuleEffect Effect;
        public string Target;
        public string Node;
    }

    /// <summary>Probe.xlsx 전체. 정탐 하나가 몇 행뿐이라 조회는 순차 탐색으로 충분하고, 순서(표 순서·Order)가 규칙이라 사전으로 바꾸지 않는다.</summary>
    [Serializable]
    public sealed class ProbeTable
    {
        public List<ProbeContactRow> Contacts = new();
        public List<ProbeRow> Probes = new();
        public List<ProbeStageRow> Stages = new();
        public List<ProbeStatementRow> Statements = new();
        public List<ProbeReactionRow> Reactions = new();
        public List<ProbeRuleRow> Rules = new();

        /// <summary>상대·주제의 정탐. 키워드는 전용 대본이 없으면 범용 대본(기획 175 §3.2). 없으면 null.</summary>
        public ProbeRow Find(string personId, ProbeTopic topic, string keyword)
        {
            ProbeRow generic = null;
            foreach (var probe in Probes)
            {
                if (probe.IsGeneric) generic = probe;
                else if (probe.PersonId == personId && probe.Topic == topic && (topic != ProbeTopic.Keyword || probe.Keyword == keyword)) return probe;
            }
            return topic == ProbeTopic.Keyword ? generic : null;
        }

        public ProbeStageRow Stage(string id) => Stages.Find(s => s.Id == id);

        public ProbeStageRow FirstStage(string probeId)
        {
            ProbeStageRow first = null;
            foreach (var stage in Stages) if (stage.ProbeId == probeId && (first == null || stage.Order < first.Order)) first = stage;
            return first;
        }

        /// <summary>단계의 대사 전부(숨은 것 포함), Order 순.</summary>
        public List<ProbeStatementRow> StatementsOf(string stageId)
        {
            var list = Statements.FindAll(s => s.StageId == stageId);
            list.Sort((a, b) => a.Order.CompareTo(b.Order));
            return list;
        }
    }
}
