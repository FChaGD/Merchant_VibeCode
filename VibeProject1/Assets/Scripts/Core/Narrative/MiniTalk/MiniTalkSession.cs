using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>미니 대사창 화면 계약 - 표시만 한다.</summary>
    public interface IMiniTalkView
    {
        /// <summary>씬이 내려가면 false.</summary>
        bool IsAvailable { get; }
        /// <param name="faceColor">그림이 없는 인물의 임시 원형 색.</param>
        void Show(string speakerName, string text, string portraitKey, Color faceColor);
        void SetVisibleLength(int length);
        void Hide();
    }

    public sealed class MiniTalkSources
    {
        public Func<IReadOnlyList<MiniTalkEntry>> Talks = Array.Empty<MiniTalkEntry>;
        public IEncounterHistoryReader History;
        public IEncounterHistoryWriter HistoryWriter;
        public EncounterConditionRegistry Conditions = EncounterConditionRegistry.CreateDefault();
        public Func<EncounterConditionContext> Context = () => default;
        public SpeakerPresentation Speakers = new(null);
    }

    /// <summary>
    /// 미니 대사창 진행 규칙(기획 174 §3, 설계 176 §5). Yarn 실행기는 한 번에 대본 하나라, 정탐·이벤트 대본이 도는 동안에도 뜨도록 대본 없이 표의 대사를 직접 재생한다.
    /// 글자 출력·자동 넘김은 상행 대화와 같은 줄 상태기를 쓰되, 마지막 대사는 닫지 않고 남긴다.
    /// </summary>
    public sealed class MiniTalkSession
    {
        private readonly MiniTalkSources sources;
        private readonly DialogueLinePlayback playback = new(autoAdvance: true);
        private IMiniTalkView view;
        private string pendingMoment;
        private MiniTalkEntry current;
        private int lineIndex;

        public MiniTalkSession(MiniTalkSources sources)
        {
            this.sources = sources;
            playback.Finished += HandleLineFinished;
        }

        public bool IsShowing => current != null;

        /// <summary>빈 곳 클릭을 다른 대사가 쓰는 동안(정탐) - 창 자체를 눌렀을 때만 넘긴다.</summary>
        public bool AdvanceOnlyOnWindow { get; set; }

        public void BindView(IMiniTalkView newView)
        {
            Dismiss();
            pendingMoment = null;
            view = newView;
        }

        /// <summary>
        /// 시점을 알린다. 바로 띄우지 않고 다음 Tick에 띄운다 - 화면을 여는 도중에 띄우면 뒤이어 오는 "화면이 바뀜" 신호가 방금 뜬 창을 닫는다.
        /// </summary>
        public void Raise(string moment) => pendingMoment = moment;

        /// <param name="held">마을 이벤트 진행 중 - 끝날 때까지 새로 띄우지 않는다.</param>
        public void Tick(float deltaSeconds, bool held)
        {
            if (view == null || !view.IsAvailable)
            {
                current = null;
                pendingMoment = null;
                playback.Stop();
                return;
            }
            if (pendingMoment != null && !held)
            {
                var moment = pendingMoment;
                pendingMoment = null;
                if (TryPick(moment, out var entry)) Begin(entry);
            }
            if (current == null) return;
            playback.Tick(deltaSeconds);
            view.SetVisibleLength(playback.VisibleLength);
        }

        /// <summary>포인터 누르기. 버튼이면 닫고, 아니면 대사를 넘긴다(마지막 대사는 남는다).</summary>
        public void Press(bool onButton, bool onWindow)
        {
            if (current == null) return;
            if (onButton)
            {
                Dismiss();
                return;
            }
            if (AdvanceOnlyOnWindow && !onWindow) return;
            playback.Click();
            view.SetVisibleLength(playback.VisibleLength);
        }

        /// <summary>닫는다 - 남은 대사는 버린다. 이미 기록했으므로 다시 뜨지 않는다.</summary>
        public void Dismiss()
        {
            if (current == null) return;
            current = null;
            playback.Stop();
            if (view.IsAvailable) view.Hide();
        }

        private bool TryPick(string moment, out MiniTalkEntry picked)
        {
            foreach (var entry in sources.Talks())
            {
                if (entry.Moment != moment || entry.Lines.Count == 0 || sources.History.HasOccurred(entry.Id)) continue;
                if (!sources.Conditions.EvaluateAll(entry.Conditions, sources.Context())) continue;
                picked = entry;
                return true;
            }
            picked = null;
            return false;
        }

        private void Begin(MiniTalkEntry entry)
        {
            // 이벤트는 끝까지 본 것만 기록하지만 이 창은 도중에 사라져도 다시 뜨지 않으므로(기획 174 §3.3) 뜨는 순간 기록한다.
            sources.HistoryWriter.RecordCompleted(entry.Id);
            current = entry;
            lineIndex = 0;
            ShowLine();
        }

        private void ShowLine()
        {
            var line = current.Lines[lineIndex];
            view.Show(sources.Speakers.NameOf(line.Speaker), line.Text, sources.Speakers.PortraitKeyOf(line.Speaker), SpeakerPresentation.ColorOf(line.Speaker));
            playback.Begin(line.Text, finishOnTypingComplete: false);
            view.SetVisibleLength(playback.VisibleLength);
        }

        private void HandleLineFinished()
        {
            if (current == null || lineIndex >= current.Lines.Count - 1) return;
            lineIndex++;
            ShowLine();
        }
    }
}
