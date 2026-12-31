using System;
using System.Collections.Generic;

namespace Game.Core
{
    public enum ProbeOfferKind { Talk, Money, Item }

    /// <summary>행동과 함께 내민 것 - 말뿐이면 Talk.</summary>
    public readonly struct ProbeOffer
    {
        public ProbeOfferKind Kind { get; }
        public string ItemId { get; }
        public int Amount { get; }

        private ProbeOffer(ProbeOfferKind kind, string itemId, int amount)
        {
            Kind = kind;
            ItemId = itemId;
            Amount = amount;
        }

        public static ProbeOffer Talk => default;
        public static ProbeOffer Money(int amount) => new(ProbeOfferKind.Money, null, amount);
        public static ProbeOffer Item(string itemId) => new(ProbeOfferKind.Item, itemId, 1);
    }

    /// <summary>한 대화의 진행 상태 - 중단했다 다시 골라도 이어진다(기획 175 §3.5). 드러난 대사·바뀐 대사는 일어난 규칙에서 되짚어 따로 저장하지 않는다.</summary>
    public sealed class ProbeProgress
    {
        public string StageId;
        public int[] Stats;
        public readonly HashSet<string> FiredRules = new();
    }

    /// <summary>
    /// 정탐 한 번의 규칙(설계 177 §2·§4) - 대사 위치, 수치, 반응 고르기, 규칙 판정. 대본 실행을 모르는 순수 C#이라 ProbeDirector가 노드를 돌린다.
    /// 위치는 번호가 아니라 대사 행으로 기억한다 - 규칙이 앞쪽에 숨은 대사를 드러내도 같은 대사로 돌아와야 한다.
    /// </summary>
    public sealed class ProbeSession
    {
        private readonly ProbeTable table;
        private readonly ProbeProgress progress;
        private readonly List<ProbeStatementRow> visible = new();
        private ProbeStageRow stage;
        private ProbeStatementRow current;   // null = 정리 대사

        public ProbeSession(ProbeTable table, ProbeRow probe, ProbeProgress progress)
        {
            this.table = table;
            this.progress = progress;
            Probe = probe;
            progress.Stats ??= (int[])probe.Stats.Clone();
            EnterStage(table.Stage(progress.StageId) ?? table.FirstStage(probe.Id));
        }

        public ProbeRow Probe { get; }
        public string StageId => stage.Id;
        public bool IsSummary => current == null;
        /// <summary>표의 StatementId와 같은 값 - 정리 대사는 Summary.</summary>
        public string StatementId => current == null ? ProbeReactionRow.Summary : current.Id;
        public string CurrentNode => current == null ? stage.SummaryNode : NodeOf(current);
        public bool CanGoBack => current == null || visible.IndexOf(current) > 0;

        public int StatOf(ProbeStat stat) => progress.Stats[(int)stat];
        public bool IsBlocked(ProbeAction action) => stage.BlockedActions.Contains(action);

        /// <summary>다음 대사로. 마지막 대사 뒤는 정리 대사, 정리 대사 뒤는 첫 대사.</summary>
        public void Advance()
        {
            var next = current == null ? 0 : visible.IndexOf(current) + 1;
            current = next < visible.Count ? visible[next] : null;
        }

        public void Back()
        {
            if (!CanGoBack) return;
            current = current == null ? visible[^1] : visible[visible.IndexOf(current) - 1];
        }

        /// <summary>지금 대사에서 이 행동에 맞는 가장 구체적인 행(설계 177 §2.2). 없으면 null.</summary>
        public ProbeReactionRow PickReaction(ProbeAction action, ProbeOffer offer)
        {
            ProbeReactionRow best = null;
            var bestScore = -1;
            foreach (var row in table.Reactions)
            {
                if (row.ProbeId != Probe.Id || row.Action != action || !Matches(row.StageId, stage.Id) || !Matches(row.StatementId, StatementId) || !MatchesOffer(row, offer)) continue;
                // 대사 > 제시물 > 단계 순으로 구체적인 쪽이 이긴다.
                var score = (IsSet(row.StatementId) ? 4 : 0) + (IsSet(row.Offer) ? 2 : 0) + (IsSet(row.StageId) ? 1 : 0);
                if (score < bestScore || (score == bestScore && row.MinAmount <= best.MinAmount)) continue;
                best = row;
                bestScore = score;
            }
            return best;
        }

        public void Lower(ProbeAction action, int amount)
        {
            var i = (int)ProbeStats.LoweredBy(action);
            progress.Stats[i] = Math.Clamp(progress.Stats[i] - amount, ProbeStats.Min, ProbeStats.Max);
        }

        /// <summary>
        /// 조건이 찬 규칙을 표 순서로 적용하고 돌려준다. 규칙마다 한 번뿐이고, 단계가 넘어가면 거기서 멈춘다. 상태는 노드가 나오기 전에 바꾼다 - 노드에 지급 명령이 있어 다시 일어나면 두 번 준다.
        /// </summary>
        public List<ProbeRuleRow> TakeDueRules()
        {
            var due = new List<ProbeRuleRow>();
            var from = stage;
            foreach (var rule in table.Rules)
            {
                if (rule.StageId != from.Id || progress.FiredRules.Contains(rule.Id) || !IsMet(rule)) continue;
                progress.FiredRules.Add(rule.Id);
                due.Add(rule);
                if (rule.Effect == ProbeRuleEffect.Next)
                {
                    EnterStage(table.Stage(rule.Target));
                    break;
                }
                if (rule.Effect == ProbeRuleEffect.Reveal) RefreshVisible();
            }
            return due;
        }

        /// <summary>이 단계에서 아직 일어나지 않은 규칙(디버그 표시).</summary>
        public List<ProbeRuleRow> PendingRules() => table.Rules.FindAll(r => r.StageId == stage.Id && !progress.FiredRules.Contains(r.Id));

        private void EnterStage(ProbeStageRow next)
        {
            stage = next;
            progress.StageId = next.Id;
            RefreshVisible();
            current = visible[0];
        }

        private void RefreshVisible()
        {
            visible.Clear();
            foreach (var s in table.StatementsOf(stage.Id)) if (!s.Hidden || FiredRuleOn(ProbeRuleEffect.Reveal, s) != null) visible.Add(s);
        }

        private string NodeOf(ProbeStatementRow statement) => FiredRuleOn(ProbeRuleEffect.Swap, statement)?.Node ?? statement.Node;

        // 같은 대사를 여러 규칙이 바꾸면 표에서 가장 뒤의 것이 이긴다.
        private ProbeRuleRow FiredRuleOn(ProbeRuleEffect effect, ProbeStatementRow statement)
            => table.Rules.FindLast(r => r.Effect == effect && r.StageId == statement.StageId && r.Target == statement.Id && progress.FiredRules.Contains(r.Id));

        private bool IsMet(ProbeRuleRow rule)
        {
            foreach (var when in rule.When) if (StatOf(when.Stat) > when.AtMost) return false;
            return true;
        }

        private static bool MatchesOffer(ProbeReactionRow row, ProbeOffer offer) => !IsSet(row.Offer) || offer.Kind switch
        {
            ProbeOfferKind.Talk => row.Offer == ProbeReactionRow.TalkOffer,
            ProbeOfferKind.Money => row.Offer == ProbeReactionRow.MoneyOffer && offer.Amount >= row.MinAmount,
            _ => row.Offer == offer.ItemId,
        };

        private static bool Matches(string cell, string value) => !IsSet(cell) || cell == value;
        private static bool IsSet(string cell) => !string.IsNullOrEmpty(cell);
    }
}
