using System;
using System.Collections.Generic;

namespace Game.Core
{
    public enum ProbePhase { Idle, Statement, Summary, Reaction, Rule, Exit, Failed }

    /// <summary>정탐 화면이 쓰는 조작(설계 177 §4).</summary>
    public interface IProbeControl
    {
        bool IsRunning { get; }
        bool CanInterrupt { get; }
        bool CanGoBack { get; }
        bool CanUse(ProbeAction action);
        void Use(ProbeAction action, ProbeOffer offer);
        void Back();
        void Interrupt();
        /// <summary>버튼을 켜고 끌 상황이 바뀌었다.</summary>
        event Action Changed;
        event Action Finished;
    }

    public sealed class ProbeDirectorSources
    {
        public IDialogueScriptRunner Runner;
        /// <summary>제시물을 넘긴다. 그 사이 없어졌으면 false.</summary>
        public Func<ProbeOffer, bool> HandOver = _ => false;
        /// <summary>코드, 요약, 원인.</summary>
        public Action<string, string, string> Fail = (_, _, _) => { };
        public Action<string> Warn = _ => { };
    }

    /// <summary>
    /// 정탐 진행(설계 177 §4) - 어느 노드를 돌릴지 정한다. 대사 하나가 대본 하나라, 끼어들기·이전은 지금 대본을 버리고 다른 노드를 새로 돌리는 것이다.
    /// 버린 대본의 끝 알림이 나중에 와도 진행을 건드리지 않게 실행마다 번호를 붙인다.
    /// 표시 대상도 겸한다 - 대본이 오류로 멈춘 것과 플레이어의 클릭을 기다리는 것을 구별하려면 줄과 선택지가 오가는 것을 알아야 한다.
    /// </summary>
    public sealed class ProbeDirector : IProbeControl, IDialoguePresentationTarget
    {
        /// <summary>맞는 반응 행이 없을 때의 공용 반응(임시 문구).</summary>
        public const string NoReactionNode = "Probe_NoReaction";

        public const string NodeMissingCode = "PROBE-01";
        public const string StartRejectedCode = "PROBE-02";
        public const string StoppedCode = "PROBE-03";
        public const string StalledCode = "PROBE-04";

        private readonly ProbeDirectorSources sources;
        private DialoguePlaybackController playback;
        private ProbeSession session;
        private int run;
        private bool awaitingPlayer;
        private string node;
        private readonly DialogueErrorWatch errors = new();
        private int scriptLower;
        private bool scriptAccept;

        public ProbeDirector(ProbeDirectorSources sources) => this.sources = sources;

        public event Action Changed;
        public event Action Finished;

        public ProbePhase Phase { get; private set; }
        public ProbeSession Session => session;
        /// <summary>마지막으로 고른 반응 행(디버그 표시). 공용 반응이면 null.</summary>
        public ProbeReactionRow LastReaction { get; private set; }

        public bool IsRunning => Phase != ProbePhase.Idle;
        // 반응·단계 전환·보상 대사는 끝까지 나와야 한다(사용자 결정) - 행동을 고를 수 있는 대사에서만 끼어든다.
        public bool CanInterrupt => Phase is ProbePhase.Statement or ProbePhase.Summary;
        public bool CanGoBack => CanInterrupt && session.CanGoBack;
        public bool CanUse(ProbeAction action) => CanInterrupt && !session.IsBlocked(action);

        public void BindPlayback(DialoguePlaybackController newPlayback)
        {
            playback = null;   // 이전 화면은 이미 파괴됐을 수 있어 건드리지 않고 버린다
            Abort();
            playback = newPlayback;
        }

        public bool TryBegin(ProbeSession newSession)
        {
            if (IsRunning || playback == null) return false;
            session = newSession;
            LastReaction = null;
            errors.Reset();
            PlayCurrent();
            return true;
        }

        public void Use(ProbeAction action, ProbeOffer offer)
        {
            if (!CanUse(action)) return;
            Cut();
            var reaction = LastReaction = session.PickReaction(action, offer);
            scriptLower = 0;
            scriptAccept = false;
            Play(reaction != null ? reaction.Node : NoReactionNode, ProbePhase.Reaction, () => Settle(action, offer, reaction));
        }

        public void Back()
        {
            if (!CanGoBack) return;
            Cut();
            session.Back();
            PlayCurrent();
        }

        public void Interrupt()
        {
            if (!CanInterrupt) return;
            Cut();
            Play(session.Probe.ExitNode, ProbePhase.Exit, Finish);
        }

        /// <summary>화면이 사라졌다 - 마무리 대사 없이 버린다. 진행 상태는 남는다.</summary>
        public void Abort()
        {
            if (!IsRunning) return;
            Cut();
            Finish();
        }

        /// <summary>대본 명령 probe_lower·probe_accept - 반응 노드에서만 뜻이 있다.</summary>
        public void LowerFromScript(int amount) => scriptLower += amount;
        public void AcceptFromScript() => scriptAccept = true;

        public void NoteScriptError(string message)
        {
            if (IsRunning) errors.Note(message);
        }

        public void Tick(float deltaSeconds)
        {
            if (!IsRunning || Phase == ProbePhase.Failed) return;
            playback.Tick(deltaSeconds);
            if (errors.Tick(deltaSeconds, awaitingPlayer)) Fail(StalledCode, "대본이 오류 뒤에 더 진행하지 않는다.");
        }

        public void PresentLine(DialogueLineData line, Action onAdvance)
        {
            awaitingPlayer = true;
            playback.PresentLine(line, () =>
            {
                awaitingPlayer = false;
                onAdvance?.Invoke();
            });
        }

        public void PresentOptions(IReadOnlyList<DialogueOptionData> options, Action<int> onChosen)
        {
            awaitingPlayer = true;
            playback.PresentOptions(options, index =>
            {
                awaitingPlayer = false;
                onChosen(index);
            });
        }

        public void EndPresentation() => playback?.EndPresentation();

        private void PlayCurrent() => Play(session.CurrentNode, session.IsSummary ? ProbePhase.Summary : ProbePhase.Statement, () =>
        {
            session.Advance();
            PlayCurrent();
        });

        // 수치와 제시물은 반응이 끝났을 때 한 번에 반영한다.
        private void Settle(ProbeAction action, ProbeOffer offer, ProbeReactionRow reaction)
        {
            var accepted = scriptAccept || (reaction != null && reaction.Accept);
            if (accepted && offer.Kind != ProbeOfferKind.Talk && !sources.HandOver(offer))
            {
                sources.Warn($"정탐 '{session.Probe.Id}': 제시한 것이 그 사이 없어져 반응의 결과를 반영하지 않는다.");
                PlayCurrent();
                return;
            }
            if (reaction != null) session.Lower(action, reaction.HasLower ? reaction.Lower : scriptLower);
            PlayRules(session.TakeDueRules(), 0);
        }

        private void PlayRules(List<ProbeRuleRow> rules, int index)
        {
            for (; index < rules.Count; index++)
            {
                // Swap의 Node는 바뀐 대사라 여기서 틀지 않는다.
                if (rules[index].Effect == ProbeRuleEffect.Swap || string.IsNullOrEmpty(rules[index].Node)) continue;
                var next = index + 1;
                Play(rules[index].Node, ProbePhase.Rule, () => PlayRules(rules, next));
                return;
            }
            PlayCurrent();
        }

        private void Play(string newNode, ProbePhase phase, Action onDone)
        {
            node = newNode;
            Phase = phase;
            awaitingPlayer = false;
            var mine = ++run;
            if (!sources.Runner.HasNode(newNode))
            {
                Fail(NodeMissingCode, "대본 노드를 찾을 수 없다(대본 컴파일 오류이거나 대본 실행기가 연결되지 않음).");
                return;
            }
            var started = sources.Runner.TryRun(newNode, this, completed =>
            {
                if (mine != run) return;
                if (completed) onDone();
                else Fail(StoppedCode, "대본이 끝나기 전에 중단되었다.");
            });
            if (!started) Fail(StartRejectedCode, "다른 대본이 아직 실행 중이라 시작할 수 없다.");
            else if (mine == run) Changed?.Invoke();
        }

        private void Cut()
        {
            run++;
            playback?.Stop();
            sources.Runner.Stop();
        }

        // 오류 화면 뒤에서 이어지지 않게 끝난 것으로 치지 않는다 - 화면은 정탐 중인 채로 멈춘다.
        private void Fail(string code, string reason)
        {
            Cut();
            Phase = ProbePhase.Failed;
            Changed?.Invoke();
            sources.Fail(code, $"정탐 '{session.Probe.Id}'(대본 노드 '{node}')가 끊겼습니다.", errors.Explain(reason));
        }

        private void Finish()
        {
            Phase = ProbePhase.Idle;
            session = null;
            Changed?.Invoke();
            Finished?.Invoke();
        }
    }
}
