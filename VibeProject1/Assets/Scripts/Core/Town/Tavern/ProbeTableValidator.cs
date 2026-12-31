using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>다른 표·대본과 맞춰 볼 때 쓰는 Id 조회.</summary>
    public sealed class ProbeContentRules
    {
        public Func<string, bool> PersonExists = _ => false;
        public Func<string, bool> KeywordExists = _ => false;
        public Func<string, bool> ItemExists = _ => false;
        public Func<int, bool> CityExists = _ => false;
        public EventScriptRules Script = new();
    }

    /// <summary>
    /// 정탐 콘텐츠 검사(설계 177 §2.5). 표 안에서 아는 것(CheckTable)은 임포터가 임포트를 막고, 다른 표·대본과 맞춰 봐야 아는 것(CheckContent)은 자산 테스트가 알린다 - 이벤트 콘텐츠와 같은 나눔이다.
    /// </summary>
    public static class ProbeTableValidator
    {
        public static List<string> CheckTable(ProbeTable table)
        {
            var errors = new List<string>();
            CheckIds(table.Probes, p => p.Id, "Probe", errors);
            CheckIds(table.Stages, s => s.Id, "Stage", errors);
            CheckIds(table.Statements, s => s.Id, "Statement", errors);
            CheckIds(table.Rules, r => r.Id, "Rule", errors);

            var contacts = new HashSet<(string, int)>();
            foreach (var c in table.Contacts)
            {
                if (!contacts.Add((c.PersonId, c.CityId))) errors.Add($"Contact '{c.PersonId}': 도시 {c.CityId}에 두 번 적혔다.");
                foreach (var condition in c.Conditions)
                    if (!EncounterConditionKeys.IsAllowedAt(condition.Key, EventPlace.Town)) errors.Add($"Contact '{c.PersonId}': 조건 '{condition.Key}'는 마을에서 쓸 수 없다.");
            }

            var generics = 0;
            var topics = new HashSet<(string, ProbeTopic, string)>();
            foreach (var p in table.Probes)
            {
                var at = $"Probe '{p.Id}'";
                if (p.IsGeneric) generics++;
                else if (IsEmpty(p.PersonId)) errors.Add($"{at}: PersonId가 비었다(범용 대본은 Topic=Keyword이고 PersonId·Keyword가 모두 비어야 한다).");
                else if (p.Topic == ProbeTopic.Keyword == IsEmpty(p.Keyword)) errors.Add($"{at}: Keyword는 Topic이 Keyword일 때만, 그때는 반드시 적는다.");
                else if (!topics.Add((p.PersonId, p.Topic, p.Keyword ?? ""))) errors.Add($"{at}: 같은 상대·주제·키워드의 정탐이 이미 있다.");
                if (IsEmpty(p.ExitNode)) errors.Add($"{at}: ExitNode가 비었다.");
                foreach (var stat in p.Stats) if (stat < ProbeStats.Min || stat > ProbeStats.Max) errors.Add($"{at}: 수치 {stat}는 {ProbeStats.Min}~{ProbeStats.Max}여야 한다.");
                if (table.FirstStage(p.Id) == null) errors.Add($"{at}: 단계가 없다.");
            }
            if (generics != 1) errors.Add($"Probe: 범용 대본(Topic=Keyword, PersonId·Keyword 빈칸)은 하나여야 하는데 {generics}개다.");

            var stageOrders = new HashSet<(string, int)>();
            foreach (var s in table.Stages)
            {
                if (table.Probes.Find(p => p.Id == s.ProbeId) == null) errors.Add($"Stage '{s.Id}': 정탐 '{s.ProbeId}'가 없다.");
                if (!stageOrders.Add((s.ProbeId, s.Order))) errors.Add($"Stage '{s.Id}': Order {s.Order}가 겹친다.");
                if (IsEmpty(s.SummaryNode)) errors.Add($"Stage '{s.Id}': SummaryNode가 비었다.");
                if (table.Statements.Find(x => x.StageId == s.Id && !x.Hidden) == null) errors.Add($"Stage '{s.Id}': 처음부터 보이는 대사가 없다.");
            }

            var statementOrders = new HashSet<(string, int)>();
            foreach (var s in table.Statements)
            {
                if (table.Stage(s.StageId) == null) errors.Add($"Statement '{s.Id}': 단계 '{s.StageId}'가 없다.");
                if (!statementOrders.Add((s.StageId, s.Order))) errors.Add($"Statement '{s.Id}': Order {s.Order}가 겹친다.");
                if (IsEmpty(s.Node)) errors.Add($"Statement '{s.Id}': Node가 비었다.");
                if (s.Id == ProbeReactionRow.Summary) errors.Add($"Statement: Id '{s.Id}'는 정리 대사 표시라 쓸 수 없다.");
            }

            var reactions = new HashSet<(string, string, string, ProbeAction, string, int)>();
            foreach (var r in table.Reactions) CheckReaction(table, r, reactions, errors);
            foreach (var r in table.Rules) CheckRule(table, r, errors);
            return errors;
        }

        private static void CheckReaction(ProbeTable table, ProbeReactionRow r, HashSet<(string, string, string, ProbeAction, string, int)> seen, List<string> errors)
        {
            var at = $"Reaction '{r.ProbeId}/{r.StageId}/{r.StatementId}/{r.Action}/{r.Offer}'";
            if (table.Probes.Find(p => p.Id == r.ProbeId) == null) errors.Add($"{at}: 정탐이 없다.");
            if (!IsEmpty(r.StageId) && table.Stage(r.StageId)?.ProbeId != r.ProbeId) errors.Add($"{at}: 단계가 이 정탐에 없다.");
            if (!IsEmpty(r.StatementId) && r.StatementId != ProbeReactionRow.Summary)
            {
                var statement = table.Statements.Find(s => s.Id == r.StatementId);
                if (statement == null || statement.StageId != r.StageId) errors.Add($"{at}: 대사가 적힌 단계에 없다.");
            }
            if (IsEmpty(r.Node)) errors.Add($"{at}: Node가 비었다.");
            if (r.HasLower && r.Lower < 0) errors.Add($"{at}: Lower는 0 이상이어야 한다.");
            if (r.MinAmount < 0 || (r.MinAmount > 0 && r.Offer != ProbeReactionRow.MoneyOffer)) errors.Add($"{at}: MinAmount는 Offer가 {ProbeReactionRow.MoneyOffer}일 때만 0 이상으로 적는다.");
            if (r.Action == ProbeAction.Money && r.Offer == ProbeReactionRow.TalkOffer) errors.Add($"{at}: 금전 제시는 말로만 할 수 없다.");
            if (r.Action != ProbeAction.Money && r.Offer == ProbeReactionRow.MoneyOffer) errors.Add($"{at}: 디냘은 금전 제시로만 내밀 수 있다.");
            if (!seen.Add((r.ProbeId, r.StageId ?? "", r.StatementId ?? "", r.Action, r.Offer ?? "", r.MinAmount))) errors.Add($"{at}: 같은 조건의 행이 이미 있다.");
        }

        private static void CheckRule(ProbeTable table, ProbeRuleRow r, List<string> errors)
        {
            var at = $"Rule '{r.Id}'";
            var stage = table.Stage(r.StageId);
            if (stage == null)
            {
                errors.Add($"{at}: 단계 '{r.StageId}'가 없다.");
                return;
            }
            if (r.When.Count == 0) errors.Add($"{at}: When이 비었다.");
            foreach (var when in r.When) if (when.AtMost < ProbeStats.Min || when.AtMost > ProbeStats.Max) errors.Add($"{at}: When의 {when.AtMost}는 {ProbeStats.Min}~{ProbeStats.Max}여야 한다.");
            if (r.Effect == ProbeRuleEffect.Next)
            {
                var target = table.Stage(r.Target);
                if (target == null || target.ProbeId != stage.ProbeId || target == stage) errors.Add($"{at}: Target '{r.Target}'은 같은 정탐의 다른 단계여야 한다.");
                return;
            }
            var statement = table.Statements.Find(s => s.Id == r.Target && s.StageId == r.StageId);
            if (statement == null) errors.Add($"{at}: Target '{r.Target}'은 같은 단계의 대사여야 한다.");
            else if (r.Effect == ProbeRuleEffect.Reveal && !statement.Hidden) errors.Add($"{at}: Reveal의 Target '{r.Target}'이 숨은 대사가 아니다.");
            if (r.Effect == ProbeRuleEffect.Swap && IsEmpty(r.Node)) errors.Add($"{at}: Swap은 바꿀 Node를 적어야 한다.");
        }

        public static List<string> CheckContent(ProbeTable table, IReadOnlyList<YarnScriptNode> scripts, ProbeContentRules rules)
        {
            var errors = new List<string>();
            foreach (var c in table.Contacts)
            {
                if (!rules.PersonExists(c.PersonId)) errors.Add($"Contact '{c.PersonId}': 인물이 없다.");
                if (!rules.CityExists(c.CityId)) errors.Add($"Contact '{c.PersonId}': 도시 {c.CityId}가 없다.");
            }
            foreach (var p in table.Probes)
            {
                if (!IsEmpty(p.PersonId) && !rules.PersonExists(p.PersonId)) errors.Add($"Probe '{p.Id}': 인물 '{p.PersonId}'가 없다.");
                if (!IsEmpty(p.Keyword) && !rules.KeywordExists(p.Keyword)) errors.Add($"Probe '{p.Id}': 키워드 '{p.Keyword}'가 없다.");
            }

            var byTitle = new Dictionary<string, YarnScriptNode>();
            foreach (var node in scripts) byTitle[node.Title] = node;

            // 다시 나올 수 있는 노드(대사·정리·반응·마무리)와 한 번만 나오는 규칙 노드.
            var repeated = new Dictionary<string, bool>();   // 노드 → 반응 노드인지
            foreach (var p in table.Probes) repeated.TryAdd(p.ExitNode, false);
            foreach (var s in table.Stages) repeated.TryAdd(s.SummaryNode, false);
            foreach (var s in table.Statements) repeated.TryAdd(s.Node, false);
            foreach (var r in table.Rules) if (r.Effect == ProbeRuleEffect.Swap) repeated.TryAdd(r.Node, false);
            repeated[ProbeDirector.NoReactionNode] = false;
            foreach (var r in table.Reactions)
            {
                if (!IsEmpty(r.Offer) && r.Offer != ProbeReactionRow.TalkOffer && r.Offer != ProbeReactionRow.MoneyOffer && !rules.ItemExists(r.Offer)) errors.Add($"Reaction '{r.Node}': 아이템 '{r.Offer}'가 없다.");
                if (repeated.TryGetValue(r.Node, out var isReaction) && !isReaction) errors.Add($"{r.Node}: 반응 노드를 다른 용도와 함께 쓸 수 없다.");
                repeated[r.Node] = true;
                if (!byTitle.TryGetValue(r.Node, out var script)) continue;
                var lowersInScript = script.Lines.Exists(l => l.CommandName == ProbeCommands.Lower);
                if (!r.HasLower && !lowersInScript) errors.Add($"{r.Node}: 표의 Lower가 비었는데 대본에 <<{ProbeCommands.Lower} 값>>이 없다.");
                if (r.HasLower && lowersInScript) errors.Add($"{r.Node}: 표의 Lower와 대본의 <<{ProbeCommands.Lower}>>를 함께 적었다 - 대본 값은 쓰이지 않는다.");
            }

            foreach (var pair in repeated)
            {
                if (byTitle.TryGetValue(pair.Key, out var node)) CheckRepeatedNode(node, pair.Value, errors);
                else errors.Add($"정탐 대본 노드 '{pair.Key}'가 없다.");
            }
            foreach (var r in table.Rules)
            {
                if (r.Effect == ProbeRuleEffect.Swap || IsEmpty(r.Node)) continue;
                if (repeated.ContainsKey(r.Node)) errors.Add($"{r.Node}: 한 번만 나와야 하는 규칙 노드를 다시 나오는 자리에도 쓴다.");
                else if (byTitle.TryGetValue(r.Node, out var node)) CheckRuleNode(node, rules.Script, errors);
                else errors.Add($"정탐 대본 노드 '{r.Node}'가 없다.");
            }
            return errors;
        }

        // 건너뛴 노드는 이 검사를 벗어나므로 이동을 막는다.
        private static void CheckRuleNode(YarnScriptNode node, EventScriptRules rules, List<string> errors)
        {
            EncounterContentValidator.ValidateCommands(node, EventPlace.Town, rules, errors);
            foreach (var line in node.Lines)
                if (line.IsCommand && line.CommandName is "jump" or "detour") errors.Add($"{node.Title}:{line.LineNumber} <<{line.CommandName}>>은(는) 정탐 대본에 쓸 수 없다.");
        }

        // 반복해 나오는 대사에서 지급하면 볼 때마다 준다(설계 177 §2.5). 다른 노드로 건너뛰면 이 검사를 벗어나므로 jump·detour도 막는다.
        private static void CheckRepeatedNode(YarnScriptNode node, bool isReaction, List<string> errors)
        {
            foreach (var line in node.Lines)
            {
                if (!line.IsCommand) continue;
                var at = $"{node.Title}:{line.LineNumber}";
                var name = line.CommandName;
                if (ProbeCommands.IsKnown(name))
                {
                    if (!isReaction) errors.Add($"{at} <<{name}>>은(는) 반응 노드에서만 쓴다.");
                    else if (!ProbeCommands.IsValid(name, line.CommandArgs)) errors.Add($"{at} <<{name}>> 형식이 아니다.");
                }
                else if (DialogueStageCommands.IsKnown(name))
                {
                    if (!DialogueStageCommands.IsValid(name, line.CommandArgs)) errors.Add($"{at} {DialogueStageCommands.UsageOf(name)} 형식이 아니다.");
                }
                else if (name is not ("if" or "elseif" or "else" or "endif" or "declare" or "wait" or "once" or "endonce"))
                {
                    errors.Add($"{at} <<{name}>>은(는) 다시 나올 수 있는 대사에 쓸 수 없다 - 지급·기록은 규칙(Rule)의 Node에 적는다.");
                }
            }
        }

        private static void CheckIds<T>(List<T> rows, Func<T, string> idOf, string sheet, List<string> errors)
        {
            var seen = new HashSet<string>();
            foreach (var row in rows)
            {
                var id = idOf(row);
                if (IsEmpty(id)) errors.Add($"{sheet}: Id가 빈 행이 있다.");
                else if (!seen.Add(id)) errors.Add($"{sheet}: Id '{id}'가 중복됐다.");
            }
        }

        private static bool IsEmpty(string s) => string.IsNullOrEmpty(s);
    }
}
