using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Core.Tests
{
    public class DialogueStageTests
    {
        private sealed class FakeStage : IDialogueStageView, IDialogueOptionsView, IDialogueStandingScaleView
        {
            public readonly List<string> Scales = new();
            public void SetStandingScale(DialogueSide side, float scale, float seconds) => Scales.Add($"{side} {scale} {seconds}");
            public bool Visible;
            public string Name;
            public string Text;
            public int Chars;
            public bool Marker;
            public readonly Dictionary<DialogueSide, StandingState> Standing = new();
            public List<DialogueOptionData> Options;
            public void SetVisible(bool visible) => Visible = visible;
            public void SetWindow(DialogueWindow window, bool emphasis) { Window = window; Emphasis = emphasis; }
            public DialogueWindow Window;
            public bool Emphasis;
            public void SetBubble(string speakerName, string text) { Name = speakerName; Text = text; }
            public void SetVisibleCharacters(int count) => Chars = count;
            public void SetContinueMarker(bool shown) => Marker = shown;
            public void SetStanding(DialogueSide side, StandingState state) => Standing[side] = state;
            public void ShowOptions(IReadOnlyList<DialogueOptionData> options, Action<int> onChosen) => Options = new List<DialogueOptionData>(options);
            public void SetOptionTimeRemaining(float fraction01) { }
            public void HideOptions() => Options = null;
        }

        private static DialogueLineData L(string speaker, string text, params string[] tags) => new(speaker, text, tags);

        [Test]
        public void Layout_FirstTagDecidesSide_AndSticks()
        {
            var layout = new DialogueStageLayout();
            Assert.AreEqual(DialogueSide.Right, layout.Apply(L("a", "1", "right")));
            Assert.AreEqual(DialogueSide.Right, layout.Apply(L("a", "2", "left")));   // 첫 대사 뒤의 자리 태그는 무시한다
            Assert.AreEqual(DialogueSide.Left, layout.Apply(L("b", "3", "left")));
            Assert.IsNull(layout.Apply(L("", "서술")));
            Assert.AreEqual("a", layout.RightSpeaker);
            Assert.AreEqual("b", layout.LeftSpeaker);
        }

        [Test]
        public void Layout_UntaggedSpeakers_FillLeftThenRight()
        {
            // 콘텐츠 검증이 막는 경우지만 실행 중엔 멈추지 않고 빈 자리에 둔다.
            var layout = new DialogueStageLayout();
            Assert.AreEqual(DialogueSide.Left, layout.Apply(L("a", "1")));
            Assert.AreEqual(DialogueSide.Right, layout.Apply(L("b", "2")));
        }

        [Test]
        public void StandScale_ResetOnUnstandAndHide_KeptOnRestand()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(_ => null));
            view.Stand(DialogueSide.Right, "a", 0f);
            view.SetScale(DialogueSide.Right, 0.2f, 0f);
            view.Stand(DialogueSide.Right, "a", 100f);
            CollectionAssert.AreEqual(new[] { "Right 0.2 0" }, stage.Scales, "같은 인물을 다시 세워도 배율은 유지된다(148 36행)");
            view.Unstand(DialogueSide.Right);
            CollectionAssert.AreEqual(new[] { "Right 0.2 0", "Right 1 0" }, stage.Scales);

            view.SetScale(DialogueSide.Left, 0.5f, 0f);
            view.Hide();
            Assert.AreEqual("Left 1 0", stage.Scales[^1], "대본이 끝나면 원래 크기로 돌아간다");
        }

        [Test]
        public void Staged_SpeakerHighlighted_ListenerDimmed_NarrationDimsBoth()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(id => id == "a" ? "에이" : null));

            view.ShowLine(L("a", "안녕", "left"));
            Assert.IsTrue(stage.Visible);
            Assert.AreEqual("에이", stage.Name);
            Assert.AreEqual("안녕", stage.Text);
            Assert.IsTrue(stage.Standing[DialogueSide.Left].Highlighted);
            Assert.IsFalse(stage.Standing[DialogueSide.Right].Visible);

            view.ShowLine(L("b", "응", "right"));
            Assert.AreEqual("b", stage.Name);   // 이름을 못 찾으면 Id
            Assert.IsFalse(stage.Standing[DialogueSide.Left].Highlighted);
            Assert.IsTrue(stage.Standing[DialogueSide.Right].Highlighted);
            Assert.AreEqual("에이", stage.Standing[DialogueSide.Left].Name);

            view.ShowLine(L("", "바람이 분다."));
            Assert.AreEqual(string.Empty, stage.Name);
            Assert.IsTrue(stage.Standing[DialogueSide.Left].Visible);
            Assert.IsFalse(stage.Standing[DialogueSide.Left].Highlighted);
            Assert.IsFalse(stage.Standing[DialogueSide.Right].Highlighted);
        }

        [Test]
        public void Staged_Hide_ResetsSidesForNextDialogue()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(null));
            view.ShowLine(L("a", "1", "left"));
            view.Hide();
            Assert.IsFalse(stage.Visible);
            Assert.IsFalse(stage.Standing[DialogueSide.Left].Visible);

            view.ShowLine(L("b", "2", "left"));
            Assert.AreEqual("b", stage.Standing[DialogueSide.Left].Name);
            Assert.IsFalse(stage.Standing[DialogueSide.Right].Visible);
        }

        [Test]
        public void Staged_ForwardsTypingAndOptions()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(null), stage);
            view.SetVisibleLength(3);
            view.SetTypingComplete(true);
            view.ShowOptions(new[] { new DialogueOptionData(0, "예", true, null) }, _ => { });
            Assert.AreEqual(3, stage.Chars);
            Assert.IsTrue(stage.Marker);
            Assert.AreEqual(1, stage.Options.Count);
            view.HideOptions();
            Assert.IsNull(stage.Options);
        }

        // 선택지 계약 분리(Docs/Refactor/2026-10-26_씬전용.md G-1, SS-12) - 선택지를 그리지 않는 화면(이벤트 대화)은 선택지 계약 없이 쓴다.
        // 그 화면에 선택지가 오면 경고로 드러내고, 숨김 호출은 조용히 넘긴다.
        [Test]
        public void ShowOptions_WithoutOptionsView_Warns()
        {
            var view = new StagedDialogueView(new FakeStage(), new SpeakerPresentation(null));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("선택지"));
            view.ShowOptions(new[] { new DialogueOptionData(0, "예", true, null) }, _ => { });
        }

        [Test]
        public void HideOptions_WithoutOptionsView_IsSilent()
        {
            var view = new StagedDialogueView(new FakeStage(), new SpeakerPresentation(null));
            Assert.DoesNotThrow(() =>
            {
                view.HideOptions();
                view.SetOptionTimeRemaining(0.5f);
                view.Hide();
            });
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void SpeakerColor_IsStablePerId()
        {
            Assert.AreEqual(SpeakerPresentation.ColorOf("Warrior01"), SpeakerPresentation.ColorOf("Warrior01"));
            Assert.AreNotEqual(SpeakerPresentation.ColorOf("Warrior01"), SpeakerPresentation.ColorOf("Archer01"));
        }

        // 3자리 무대·명시 배치·밝기·이름 덮어쓰기·그림 없음(설계 140 §5)
        [Test]
        public void Center_TagAssignsCenter()
        {
            var layout = new DialogueStageLayout();
            Assert.AreEqual(DialogueSide.Center, layout.Apply(L("a", "1", "center")));
            Assert.AreEqual("a", layout.CenterSpeaker);
        }

        [Test]
        public void Stand_PlacesWithoutSpeaking_SpeakerKeepsStoodSlot()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(id => id));
            view.ShowLine(L("", "서술"));
            view.Stand(DialogueSide.Right, "ifine", 20);
            Assert.IsTrue(stage.Standing[DialogueSide.Right].Visible);
            Assert.AreEqual(0.2f, stage.Standing[DialogueSide.Right].Brightness, 1e-4f);
            view.ShowLine(L("ifine", "누구시죠?", "left"));   // 이미 선 인물은 새 자리를 받지 않는다
            Assert.IsTrue(stage.Standing[DialogueSide.Right].Highlighted);
            Assert.IsFalse(stage.Standing[DialogueSide.Left].Visible);
        }

        [Test]
        public void Stand_MovesExistingFigure_UnstandClears()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(id => id));
            view.Stand(DialogueSide.Right, "ifine", 100);
            view.Stand(DialogueSide.Center, "ifine", 100);
            Assert.IsFalse(stage.Standing[DialogueSide.Right].Visible, "같은 인물은 한 자리에만 선다");
            Assert.IsTrue(stage.Standing[DialogueSide.Center].Visible);
            view.Unstand(DialogueSide.Center);
            Assert.IsFalse(stage.Standing[DialogueSide.Center].Visible);
        }

        // 대사창·해설용 대사창·강조창(기획 135 §4) - 강조는 그 줄에만, 창 선택은 대본이 끝날 때까지.
        [Test]
        public void Frame_SelectsWindow_EmphasisIsPerLine_HideResets()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(id => id));
            view.ShowLine(L("", "a"));
            Assert.AreEqual(DialogueWindow.Speech, stage.Window);
            view.SetFrame(DialogueWindow.Narration);
            view.ShowLine(L("", "b", DialogueTags.Emphasis));
            Assert.AreEqual(DialogueWindow.Narration, stage.Window);
            Assert.IsTrue(stage.Emphasis);
            view.ShowLine(L("", "c"));
            Assert.AreEqual(DialogueWindow.Narration, stage.Window);
            Assert.IsFalse(stage.Emphasis);
            view.Hide();
            view.ShowLine(L("", "d"));
            Assert.AreEqual(DialogueWindow.Speech, stage.Window);
        }

        [Test]
        public void AsTag_OverridesNameOnly()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(id => "이피네"));
            view.ShowLine(L("ifine", "누구시죠?", "center", "as:의문의_여자"));
            Assert.AreEqual("의문의 여자", stage.Name);
            Assert.AreEqual("의문의 여자", stage.Standing[DialogueSide.Center].Name);
            view.ShowLine(L("ifine", "다음"));
            Assert.AreEqual("이피네", stage.Name, "덮어쓰기는 그 줄에만");
        }

        // 이름을 밝히기 전 인물(기획 135 39~60행) - 말하기 전엔 이름이 없고, 서술 줄에서도 마지막 표시 이름을 유지한다.
        [Test]
        public void StandingName_FollowsLastShownName()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(id => "이피네"));
            view.Stand(DialogueSide.Center, "ifine", 20);
            view.ShowLine(L("", "형체가 보였다."));
            Assert.AreEqual(string.Empty, stage.Standing[DialogueSide.Center].Name);
            view.ShowLine(L("ifine", "누구시죠?", "as:의문의_여자"));
            view.ShowLine(L("", "서술"));
            Assert.AreEqual("의문의 여자", stage.Standing[DialogueSide.Center].Name);
            view.ShowLine(L("ifine", "잘 부탁드려요."));
            Assert.AreEqual("이피네", stage.Standing[DialogueSide.Center].Name);
        }

        [Test]
        public void PortraitNone_NameOnly()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(id => "자경대", id => SpeakerPresentation.NoPortrait));
            view.ShowLine(L("guard", "멈춰라", "left"));
            Assert.AreEqual("자경대", stage.Name);
            Assert.IsFalse(stage.Standing[DialogueSide.Left].Visible);
        }

        [Test]
        public void Hide_ClearsStoodSlots()
        {
            var stage = new FakeStage();
            var view = new StagedDialogueView(stage, new SpeakerPresentation(id => id));
            view.Stand(DialogueSide.Right, "ifine", 100);
            view.Hide();
            view.ShowLine(L("", "서술"));
            Assert.IsFalse(stage.Standing[DialogueSide.Right].Visible);
        }

        // 아이템·마차 그림(설계 141 §7) - 이름 칸 없이 그림만.
        [Test]
        public void StandObject_UsesSpriteAndNoName()
        {
            var stage = new FakeStage();
            var sprite = UnityEngine.Sprite.Create(new UnityEngine.Texture2D(2, 2), new UnityEngine.Rect(0, 0, 2, 2), UnityEngine.Vector2.zero);
            var view = new StagedDialogueView(stage, new SpeakerPresentation(id => null, null, id => id == "item:note" ? sprite : null));
            view.Stand(DialogueSide.Center, "item:note", 100);
            var state = stage.Standing[DialogueSide.Center];
            Assert.IsTrue(state.Visible);
            Assert.AreSame(sprite, state.Sprite);
            Assert.AreEqual(string.Empty, state.Name);
            UnityEngine.Object.DestroyImmediate(sprite.texture);
        }
    }
}
