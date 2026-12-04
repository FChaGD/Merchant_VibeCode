using System;
using System.Collections.Generic;
using NUnit.Framework;
using FakeScreens = Game.Core.Tests.EventPresentationTargetTests.FakeScreens;

namespace Game.Core.Tests
{
    /// <summary>도착 이벤트 실행기(설계 139 §3.2) - 도착 장소 확정 이벤트만 고르고, 끝나면 한 번 알린다. 고를 것이 없거나 시작 실패면 거짓.</summary>
    public class ArrivalEventRunnerTests
    {
        private sealed class Content : IEncounterContentReader
        {
            public readonly List<EventEntry> List = new();
            public IReadOnlyList<EventEntry> Events => List;
            public IReadOnlyList<EventEntry> EventsAt(EventPlace place) => List.FindAll(e => e.Place == place);
            public IReadOnlyList<DialogueEntry> Dialogues => Array.Empty<DialogueEntry>();
            public IReadOnlyList<PersonEntry> People => Array.Empty<PersonEntry>();
            public bool TryGetEvent(string id, out EventEntry entry) { entry = List.Find(e => e.Id == id); return entry != null; }
            public bool TryGetDialogue(string id, out DialogueEntry entry) { entry = null; return false; }
            public bool TryGetPerson(string id, out PersonEntry entry) { entry = null; return false; }
        }

        private sealed class Runner : IDialogueScriptRunner
        {
            public string Node;
            public bool Fail;
            public Action<bool> OnFinished;
            public bool IsRunning => OnFinished != null;
            public bool HasNode(string node) => true;
            public bool TryRun(string node, IDialoguePresentationTarget target, Action<bool> onFinished)
            {
                if (Fail) return false;
                Node = node;
                OnFinished = onFinished;
                return true;
            }
            public void Stop() => Complete(false);
            public void Complete(bool completed) { var cb = OnFinished; OnFinished = null; cb?.Invoke(completed); }
        }

        private Content content;
        private Runner runner;
        private EncounterHistory history;
        private ArrivalEventRunner arrival;
        private int done;

        [SetUp]
        public void SetUp()
        {
            content = new Content();
            content.List.Add(new EventEntry { Id = "T1", YarnNode = "T1_Node", Occurrence = EventOccurrence.Fixed, Place = EventPlace.Trip });
            content.List.Add(new EventEntry { Id = "A1", YarnNode = "A1_Node", Occurrence = EventOccurrence.Fixed, Place = EventPlace.Arrival, Repeat = EventRepeat.Once });
            runner = new Runner();
            history = new EncounterHistory();
            done = 0;
            arrival = new ArrivalEventRunner(new EventEncounterSources
            {
                Content = content,
                History = history,
                HistoryWriter = history,
                Runner = runner,
                Router = new EventEffectCommandRouter(),
            });
            arrival.BindScreens(new FakeScreens());
        }

        [Test]
        public void TryRun_PicksArrivalEventOnly()
        {
            Assert.IsTrue(arrival.TryRun(() => done++));
            Assert.AreEqual("A1_Node", runner.Node);
            Assert.IsTrue(arrival.IsRunning);
        }

        [Test]
        public void TryRun_NoCandidate_False()
        {
            content.List.RemoveAll(e => e.Place == EventPlace.Arrival);
            Assert.IsFalse(arrival.TryRun(() => done++));
            Assert.AreEqual(0, done);
        }

        [Test]
        public void TryRun_ConditionFalse_False()
        {
            content.List.Find(e => e.Id == "A1").Conditions = EncounterConditionParser.Parse("flag:never");
            Assert.IsFalse(arrival.TryRun(() => done++));
        }

        [Test]
        public void Finish_CallsOnDoneOnce()
        {
            arrival.TryRun(() => done++);
            runner.Complete(true);
            Assert.AreEqual(1, done);
            Assert.IsFalse(arrival.IsRunning);
        }

        [Test]
        public void OnceEvent_NotRepeated()
        {
            arrival.TryRun(() => done++);
            runner.Complete(true);
            history.ResetTrip();
            Assert.IsFalse(arrival.TryRun(() => done++), "게임 전체 1회 이벤트는 다시 고르지 않는다");
        }

        [Test]
        public void NodeFailure_FalseNoOnDone()
        {
            runner.Fail = true;
            Assert.IsFalse(arrival.TryRun(() => done++));
            Assert.AreEqual(0, done);
            Assert.IsFalse(arrival.IsRunning);
        }
    }
}
