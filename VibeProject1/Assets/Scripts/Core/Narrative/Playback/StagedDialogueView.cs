using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 대사 실행기의 화면 계약(IDialogueView)을 말풍선·좌우 스탠딩 화면(IDialogueStageView)으로 바꾼다(설계 88 §5). 말하는 쪽 밝게·듣는 쪽 어둡게·서술은 양쪽 어둡게,
    /// 대화에 나오지 않은 자리는 숨김. 대화가 끝나 화면을 닫으면(Hide) 자리 배정을 비운다 - 다음 대화는 새로 배정한다.
    /// 선택지 화면은 선택적이다(Docs/Refactor/2026-10-26_씬전용.md G-1) - 없는 화면(이벤트 대화)에 선택지가 오면 대본이 그 자리에서 멈추므로 경고로 드러낸다.
    /// 이벤트는 선택지를 선택 화면으로 보내 이 경로로 오지 않는다(EventPresentationTarget).
    /// </summary>
    public sealed class StagedDialogueView : IDialogueView, IDialogueStageCommandTarget
    {
        private readonly IDialogueStageView stage;
        private readonly IDialogueOptionsView options;
        private readonly SpeakerPresentation speakers;
        private readonly DialogueStageLayout layout = new();
        private DialogueSide? activeSide;
        // 화자별 마지막 표시 이름 - 말하기 전에 세워 둔 인물의 이름이 먼저 드러나지 않게, 서술 줄에서 본명으로 돌아가지 않게(기획 135 39~60행).
        private readonly Dictionary<string, string> shownNames = new();
        private DialogueWindow window;
        private readonly HashSet<DialogueSide> scaled = new();

        private readonly IDialogueLineObserver lineObserver;

        /// <param name="lineObserver">줄마다 알릴 추가 대상(획득 안내 허브, 설계 145 §5.2) - 화면 자신이 관찰자면 그쪽도 그대로 알린다.</param>
        public StagedDialogueView(IDialogueStageView stage, SpeakerPresentation speakers, IDialogueOptionsView options = null, IDialogueLineObserver lineObserver = null)
        {
            this.stage = stage;
            this.lineObserver = lineObserver;
            this.options = options;
            this.speakers = speakers;
        }

        public void ShowLine(DialogueLineData line)
        {
            (stage as IDialogueLineObserver)?.OnLine(line);
            lineObserver?.OnLine(line);
            stage.SetVisible(true);
            stage.SetWindow(window, line.HasTag(DialogueTags.Emphasis));
            activeSide = layout.Apply(line);
            // 이름 칸 덮어쓰기는 그 줄에만(설계 140 §5.3). 공백은 `_`로 쓴다.
            var name = line.TryGetTagValue(DialogueTags.As, out var shown) && !string.IsNullOrEmpty(shown) ? shown.Replace('_', ' ') : speakers.NameOf(line.SpeakerId);
            if (!string.IsNullOrEmpty(line.SpeakerId)) shownNames[line.SpeakerId] = name;
            DrawStanding();
            stage.SetBubble(name, line.Text);
        }

        /// <summary>이후 줄을 낼 창(`frame`) - 대본이 끝나면 대사창으로 돌아간다.</summary>
        public void SetFrame(DialogueWindow frame) => window = frame;

        /// <summary>대사 없이 자리에 세운다(`stand`, 설계 140 §5.2). brightnessPercent = 원래 색이 보이는 정도 0~100.</summary>
        public void Stand(DialogueSide side, string speakerId, float brightnessPercent)
        {
            layout.Stand(side, speakerId, brightnessPercent / 100f);
            DrawStanding();
        }

        public void Unstand(DialogueSide side)
        {
            layout.Unstand(side);
            ResetScale(side);
            DrawStanding();
        }

        /// <summary>배율은 자리의 상태다 - 같은 자리에 다시 세워도 유지되고(밝기만 바꾸는 경우, 148 36행), 내리거나 대본이 끝나면 원래 크기로 돌아간다.</summary>
        public void SetScale(DialogueSide side, float scale, float seconds)
        {
            if (stage is not IDialogueStandingScaleView view)
            {
                UnityEngine.Debug.LogWarning($"<<{DialogueStageCommands.StandScale}>>: 이 대화 화면은 그림 크기를 바꿀 수 없다 - 건너뜀");
                return;
            }
            scaled.Add(side);
            view.SetStandingScale(side, scale, seconds);
        }

        private void ResetScale(DialogueSide side)
        {
            if (scaled.Remove(side)) (stage as IDialogueStandingScaleView)?.SetStandingScale(side, 1f, 0f);
        }

        public void SetVisibleLength(int length) => stage.SetVisibleCharacters(length);
        public void SetTypingComplete(bool complete) => stage.SetContinueMarker(complete);
        public void ShowOptions(IReadOnlyList<DialogueOptionData> visibleOptions, Action<int> onChosen)
        {
            if (options == null)
            {
                UnityEngine.Debug.LogWarning($"{nameof(StagedDialogueView)}: 선택지를 그릴 화면이 없는 대화에 선택지 {visibleOptions.Count}개가 왔다 - 대본이 이 자리에서 멈춘다.");
                return;
            }
            options.ShowOptions(visibleOptions, onChosen);
        }

        public void SetOptionTimeRemaining(float fraction01) => options?.SetOptionTimeRemaining(fraction01);
        public void HideOptions() => options?.HideOptions();

        public void Hide()
        {
            layout.Reset();
            foreach (var side in DialogueStageLayout.Sides) ResetScale(side);
            activeSide = null;
            shownNames.Clear();
            window = DialogueWindow.Speech;
            options?.HideOptions();
            foreach (var side in DialogueStageLayout.Sides) stage.SetStanding(side, StandingState.Hidden);
            stage.SetVisible(false);
        }

        private void DrawStanding()
        {
            foreach (var side in DialogueStageLayout.Sides) ApplyStanding(side, layout.OccupantOf(side));
        }

        // 그림 키 None = 그림 없이 이름만(설계 140 §5.4) - 자리를 비운다.
        private void ApplyStanding(DialogueSide side, string speakerId)
        {
            if (string.IsNullOrEmpty(speakerId) || speakers.HasNoPortrait(speakerId))
            {
                stage.SetStanding(side, StandingState.Hidden);
                return;
            }
            var active = activeSide == side;
            shownNames.TryGetValue(speakerId, out var name);
            stage.SetStanding(side, new StandingState(true, name ?? string.Empty, SpeakerPresentation.ColorOf(speakerId), active, layout.BrightnessOf(side), speakers.PortraitKeyOf(speakerId), speakers.SpriteOf(speakerId)));
        }
    }
}
