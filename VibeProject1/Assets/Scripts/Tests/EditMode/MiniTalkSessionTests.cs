using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>미니 대사창 진행·행 규칙(설계 176 §3·§5).</summary>
    public class MiniTalkSessionTests
    {
        private sealed class View : IMiniTalkView
        {
            public bool Available = true;
            public string Text;
            public int Length;
            public bool Visible;
            public bool IsAvailable => Available;
            public void Show(string speakerName, string text, string portraitKey, Color faceColor)
            {
                Visible = true;
                Text = text;
            }
            public void SetVisibleLength(int length) => Length = length;
            public void Hide() => Visible = false;
        }

        private static readonly string Moment = MiniTalkMoments.Category(TownFacilityCatalog.CategoryIds[0]);
        private EncounterHistory history;
        private List<MiniTalkEntry> talks;
        private View view;
        private MiniTalkSession session;

        [SetUp]
        public void SetUp()
        {
            history = new EncounterHistory();
            talks = new List<MiniTalkEntry> { Talk("A", "첫 대사", "둘째 대사") };
            view = new View();
            session = new MiniTalkSession(new MiniTalkSources { Talks = () => talks, History = history, HistoryWriter = history, Context = () => EncounterConditionContextFactory.CreateGlobal(default, history) });
            session.BindView(view);
        }

        private static MiniTalkEntry Talk(string id, params string[] lines)
        {
            var entry = new MiniTalkEntry { Id = id, Moment = Moment };
            foreach (var line in lines) entry.Lines.Add(new MiniTalkLine { Speaker = "X", Text = line });
            return entry;
        }

        private void Open()
        {
            session.Raise(Moment);
            session.Tick(0.01f, held: false);
        }

        [Test]
        public void Shows_OnNextTick_AndRecordsOnce()
        {
            session.Raise(Moment);
            Assert.IsFalse(view.Visible);
            session.Dismiss(); // 화면을 여는 도중에 오는 화면 바뀜 신호
            session.Tick(0.01f, held: false);
            Assert.IsTrue(view.Visible);
            Assert.IsTrue(history.HasOccurred("A"));

            session.Dismiss();
            Assert.IsFalse(view.Visible);
            Open();
            Assert.IsFalse(view.Visible);
        }

        [Test]
        public void AdvancesAutomatically_AndKeepsLastLine()
        {
            Open();
            for (var i = 0; i < 40; i++) session.Tick(0.1f, held: false);
            Assert.AreEqual("둘째 대사", view.Text);
            for (var i = 0; i < 200; i++) session.Tick(0.1f, held: false);
            session.Press(onButton: false, onWindow: false);
            Assert.IsTrue(view.Visible);
            Assert.AreEqual("둘째 대사".Length, view.Length);
        }

        [Test]
        public void Press_CompletesThenAdvances_ButtonCloses()
        {
            Open();
            session.Press(onButton: false, onWindow: false);
            Assert.AreEqual("첫 대사".Length, view.Length);
            session.Press(onButton: false, onWindow: false);
            Assert.AreEqual("둘째 대사", view.Text);
            session.Press(onButton: true, onWindow: false);
            Assert.IsFalse(view.Visible);
        }

        [Test]
        public void AdvanceOnlyOnWindow_IgnoresPressElsewhere()
        {
            session.AdvanceOnlyOnWindow = true;
            Open();
            session.Press(onButton: false, onWindow: false);
            Assert.Less(view.Length, "첫 대사".Length);
            session.Press(onButton: false, onWindow: true);
            Assert.AreEqual("첫 대사".Length, view.Length);
        }

        [Test]
        public void Held_WaitsUntilReleased()
        {
            session.Raise(Moment);
            session.Tick(0.01f, held: true);
            Assert.IsFalse(view.Visible);
            session.Tick(0.01f, held: false);
            Assert.IsTrue(view.Visible);
        }

        [Test]
        public void PicksFirstMatchingRow_ByConditionAndMoment()
        {
            talks[0].Conditions.Add(new EncounterCondition { Key = EncounterConditionKeys.Seen, Argument = "Before" });
            talks.Add(Talk("B", "다른 대사"));
            Open();
            Assert.AreEqual("다른 대사", view.Text);
            Assert.IsFalse(history.HasOccurred("A"));

            history.RecordCompleted("Before");
            Open();
            Assert.AreEqual("첫 대사", view.Text);
        }

        [Test]
        public void MissingView_DoesNotRecord()
        {
            view.Available = false;
            Open();
            Assert.IsFalse(history.HasOccurred("A"));
            session.BindView(null);
            Open();
            Assert.IsFalse(history.HasOccurred("A"));
        }

        [Test]
        public void ViewLostWhileShowing_StopsQuietly()
        {
            Open();
            view.Available = false;
            session.Tick(0.1f, held: false);
            Assert.IsFalse(session.IsShowing);
        }

        [Test]
        public void CheckRow_FindsAuthoringMistakes()
        {
            Assert.IsNull(MiniTalkMoments.CheckRow(Talk("A", "대사")));
            Assert.IsNotNull(MiniTalkMoments.CheckRow(Talk("A")));
            var wrongMoment = Talk("A", "대사");
            wrongMoment.Moment = "Category:Nowhere";
            Assert.IsNotNull(MiniTalkMoments.CheckRow(wrongMoment));
            var tripOnly = Talk("A", "대사");
            tripOnly.Conditions.Add(new EncounterCondition { Key = EncounterConditionKeys.Road, Argument = "1" });
            Assert.IsNotNull(MiniTalkMoments.CheckRow(tripOnly));
        }
    }
}
