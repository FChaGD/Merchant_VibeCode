using System;
using System.Collections.Generic;
using NUnit.Framework;
using FakeScreens = Game.Core.Tests.EventPresentationTargetTests.FakeScreens;

namespace Game.Core.Tests
{
    /// <summary>마을 이벤트 실행(설계 149 §3) - 시점별 고르기, 시설 진입은 장막을 다 내린 뒤 시작, 대본이 끊기면 원인과 함께 오류로 끝낸다.</summary>
    public class TownEventRunnerTests
    {
        private sealed class Content : IEncounterContentReader
        {
            public readonly List<EventEntry> List = new();
            public IReadOnlyList<EventEntry> Events => List;
            public IReadOnlyList<EventEntry> EventsAt(EventPlace place) => new EncounterEventLists(List).At(place);
            public IReadOnlyList<DialogueEntry> Dialogues => Array.Empty<DialogueEntry>();
            public IReadOnlyList<PersonEntry> People => Array.Empty<PersonEntry>();
            public bool TryGetEvent(string id, out EventEntry entry) { entry = List.Find(e => e.Id == id); return entry != null; }
            public bool TryGetDialogue(string id, out DialogueEntry entry) { entry = null; return false; }
            public bool TryGetPerson(string id, out PersonEntry entry) { entry = null; return false; }
        }

        private sealed class Runner : IDialogueScriptRunner
        {
            public string Node;
            public IDialoguePresentationTarget Target;
            public bool Fail;
            public Action<bool> OnFinished;
            public bool IsRunning => OnFinished != null;
            public bool Missing;
            public bool HasNode(string node) => !Missing;
            public bool TryRun(string node, IDialoguePresentationTarget target, Action<bool> onFinished)
            {
                if (Fail) return false;
                Node = node;
                Target = target;
                OnFinished = onFinished;
                return true;
            }
            public void Stop() => Complete(false);
            public void Complete(bool completed) { var cb = OnFinished; OnFinished = null; cb?.Invoke(completed); }
        }

        private sealed class Notices : IAcquisitionNoticeView
        {
            public readonly List<string> Shown = new();
            public bool IsAvailable => true;
            public void Show(string text) => Shown.Add(text);
        }

        private sealed class Effects : IOpeningEffectsView
        {
            public bool Covered;
            public float Seconds;
            public Action CurtainDone;
            public void SetVignette(OpeningVignette mode) { }
            public void SetDialogueDim(bool shown) { }
            public void SetUIHidden(bool hidden) { }
            public void SetBackground(string key, float fadeSeconds, Action onDone) => onDone();
            public void SetCurtain(bool covered, float seconds, Action onDone)
            {
                Covered = covered;
                if (seconds <= 0f) { onDone?.Invoke(); return; }
                Seconds = seconds;
                CurtainDone = onDone;
            }
        }

        private sealed class Fatal : IFatalErrorReporter
        {
            public readonly List<FatalError> Errors = new();
            public void Report(FatalError error) => Errors.Add(error);
        }

        private Fatal fatal;
        private Content content;
        private Runner runner;
        private EncounterHistory history;
        private EventEffectCommandRouter router;
        private FakeScreens inner;
        private Effects fx;
        private Notices notices;
        private TownEventRunner town;
        private int done;

        [SetUp]
        public void SetUp()
        {
            content = new Content();
            content.List.Add(Town("V", TownEventMoments.Enter));
            content.List.Add(Town("I", TownEventMoments.Facility(TownFacilityIds.Inn)));
            runner = new Runner();
            history = new EncounterHistory();
            router = new EventEffectCommandRouter();
            inner = new FakeScreens();
            fx = new Effects();
            notices = new Notices();
            done = 0;
            fatal = new Fatal();
            town = new TownEventRunner(new EventEncounterSources
            {
                Content = content, History = history, HistoryWriter = history, Runner = runner, Router = router,
                Context = () => new EncounterConditionContext(default, false, 0, 0, 0, 0, 0f, history),
            }, new OpeningStageCommandRouter(_ => { }), 4f, fatal);
            town.BindScreens(new OpeningScreens(inner, notices, fx));
        }

        private static EventEntry Town(string id, string moment) => new()
        {
            Id = id, YarnNode = id + "_Node", Occurrence = EventOccurrence.Fixed, Place = EventPlace.Town, Repeat = EventRepeat.Once, Moment = moment,
        };

        [Test]
        public void Enter_PicksEnterOnly_Once_WithoutCurtain()
        {
            Assert.IsTrue(town.TryRunEnter());
            Assert.AreEqual("V_Node", runner.Node);
            Assert.IsFalse(fx.Covered);
            Assert.IsTrue(town.RunningCondition.IsActive);
            runner.Complete(true);
            Assert.IsFalse(town.RunningCondition.IsActive);
            Assert.IsFalse(town.TryRunEnter(), "게임 전체 1회");
        }

        [Test]
        public void Enter_ConditionFalse_False()
        {
            content.List[0].Conditions = EncounterConditionParser.Parse("seen:S1_Checkpoint");
            Assert.IsFalse(town.TryRunEnter());
            Assert.IsFalse(town.IsRunning);
            history.RecordCompleted("S1_Checkpoint");
            Assert.IsTrue(town.TryRunEnter());
        }

        [Test]
        public void Facility_CurtainFirst_ThenEvent_ThenDone()
        {
            Assert.IsTrue(town.TryRunFacility(TownFacilityIds.Inn, () => done++));
            Assert.IsTrue(fx.Covered);
            Assert.AreEqual(4f, fx.Seconds);
            Assert.IsNull(runner.Node, "장막이 다 내려오기 전에는 이벤트 화면을 열지 않는다 - 버튼이 보이는 채로 어두워진다");
            CollectionAssert.DoesNotContain(inner.Calls, "ShowDialogue");
            Assert.IsTrue(town.RunningCondition.IsActive, "그동안 입력은 막는다");
            fx.CurtainDone();
            Assert.AreEqual("I_Node", runner.Node);
            Assert.AreEqual(0, done);
            runner.Complete(true);
            Assert.AreEqual(1, done);
            Assert.IsFalse(town.IsRunning);
        }

        [Test]
        public void Facility_NoEvent_False()
        {
            Assert.IsFalse(town.TryRunFacility(TownFacilityIds.Stable, () => done++));
            Assert.IsFalse(fx.Covered);
            Assert.AreEqual(0, done);
        }

        [Test]
        public void AfterRest_CoversAtOnce_ClosesScreens_ThenStarts()
        {
            Assert.IsFalse(town.TryRunAfterRest(() => done++), "이벤트가 없으면 부른 쪽이 숙소로 돌아간다");
            Assert.AreEqual(0, done);
            content.List.Add(Town("R", TownEventMoments.AfterRest));
            Assert.IsTrue(town.TryRunAfterRest(() =>
            {
                done++;
                Assert.IsTrue(fx.Covered, "덮인 뒤에 닫아야 마을 화면이 비치지 않는다");
                Assert.IsNull(runner.Node, "대본이 배경을 깔기 전에 닫는다");
            }));
            Assert.AreEqual("R_Node", runner.Node);
            Assert.IsTrue(town.TryRunAfterRest(() => done += 10), "연달아 눌러도 한 번만");
            runner.Complete(true);
            Assert.AreEqual(1, done);
            Assert.IsFalse(town.IsRunning);
            Assert.IsFalse(town.TryRunAfterRest(() => done++), "게임 전체 1회");
        }

        [Test]
        public void Facility_WhileFading_IgnoresSecondPress()
        {
            town.TryRunFacility(TownFacilityIds.Inn, () => done++);
            Assert.IsTrue(town.TryRunFacility(TownFacilityIds.Inn, () => done += 10), "부른 쪽이 화면을 바로 열지 않게 맡은 것으로 답한다");
            fx.CurtainDone();
            runner.Complete(true);
            Assert.AreEqual(1, done);
        }

        [Test]
        public void Facility_NodeMissing_Fatal()
        {
            runner.Fail = runner.Missing = true;
            town.TryRunFacility(TownFacilityIds.Inn, () => done++);
            fx.CurtainDone();
            AssertFatal(TownEventRunner.NodeMissingCode, "I_Node");
        }

        [Test]
        public void Facility_StartRejected_Fatal()
        {
            runner.Fail = true;
            town.TryRunFacility(TownFacilityIds.Inn, () => done++);
            fx.CurtainDone();
            AssertFatal(TownEventRunner.StartRejectedCode, "거부");
        }

        // 끊긴 채 시설 화면으로 넘어가면 나가기가 잠긴 숙소에 갇힌다 - 원인을 보이고 끝낸다(사용자 결정 2026-12-12).
        private void AssertFatal(string code, string cause)
        {
            Assert.AreEqual(1, fatal.Errors.Count);
            Assert.AreEqual(code, fatal.Errors[0].Code);
            StringAssert.Contains(cause, fatal.Errors[0].Cause);
            StringAssert.Contains("'I'", fatal.Errors[0].Summary);
            Assert.AreEqual(0, done, "시설 화면을 열지 않는다");
            Assert.IsTrue(town.RunningCondition.IsActive, "오류 화면 뒤의 입력은 계속 막는다");
            Assert.IsFalse(history.HasOccurred("I"));
        }

        [Test]
        public void Stalled_AfterError_FatalWithFirstError()
        {
            town.TryRunFacility(TownFacilityIds.Inn, () => done++);
            fx.CurtainDone();
            town.Tick(60f);
            Assert.IsEmpty(fatal.Errors, "오류가 없으면 오래 걸려도 끊긴 것이 아니다");
            town.NoteScriptError("No Command \"fadee\" was found.");
            town.NoteScriptError("여파");
            town.Tick(5f);
            Assert.IsEmpty(fatal.Errors);
            town.Tick(2f);
            AssertFatal(TownEventRunner.StalledCode, "fadee");
            town.Tick(60f);
            Assert.AreEqual(1, fatal.Errors.Count, "한 번만 알린다");
        }

        [Test]
        public void ErrorButStillTalking_NotFatal()
        {
            town.TryRunFacility(TownFacilityIds.Inn, () => done++);
            fx.CurtainDone();
            town.NoteScriptError("경미한 오류");
            runner.Target.PresentLine(new DialogueLineData("", "대사", null), () => { });
            town.Tick(60f);
            Assert.IsEmpty(fatal.Errors, "대사를 보여 주고 있으면 멈춘 것이 아니다");
        }

        [Test]
        public void NoFatalScreen_ContinuesAsBefore()
        {
            town = new TownEventRunner(new EventEncounterSources
            {
                Content = content, History = history, HistoryWriter = history, Runner = runner, Router = router,
                Context = () => new EncounterConditionContext(default, false, 0, 0, 0, 0, 0f, history),
            }, null, 4f);
            town.BindScreens(new OpeningScreens(inner, notices, fx));
            runner.Fail = true;
            town.TryRunFacility(TownFacilityIds.Inn, () => done++);
            fx.CurtainDone();
            Assert.AreEqual(1, done);
            Assert.IsFalse(fx.Covered);
            Assert.IsFalse(town.IsRunning);
        }

        [Test]
        public void Facility_StoppedScript_Fatal()
        {
            town.TryRunFacility(TownFacilityIds.Inn, () => done++);
            fx.CurtainDone();
            runner.Complete(false);
            AssertFatal(TownEventRunner.StoppedCode, "중단");
        }

        [Test]
        public void Abort_WhileFading_DropsRequest()
        {
            town.TryRunFacility(TownFacilityIds.Inn, () => done++);
            var late = fx.CurtainDone;
            inner.IsAvailable = false;   // Hub 언로드
            town.Abort();
            late();
            Assert.IsNull(runner.Node);
            Assert.AreEqual(0, done);
            Assert.IsFalse(town.IsRunning);
        }

        [Test]
        public void Abort_WhileRunning_NoRecordNoDone()
        {
            town.TryRunFacility(TownFacilityIds.Inn, () => done++);
            fx.CurtainDone();
            town.Abort();
            runner.Complete(true);
            Assert.AreEqual(0, done);
            Assert.IsFalse(history.HasOccurred("I"));
            Assert.IsFalse(fx.Covered);
        }

        [Test]
        public void EffectResults_GoToNotices()
        {
            town.TryRunEnter();
            router.PresentResult("쪽지 획득", () => { });
            runner.Complete(true);
            CollectionAssert.AreEqual(new[] { "쪽지 획득" }, notices.Shown);
        }

        [Test]
        public void NoScreens_False()
        {
            town.BindScreens(null);
            Assert.IsFalse(town.TryRunEnter());
            Assert.IsFalse(town.TryRunFacility(TownFacilityIds.Inn, () => done++));
        }
    }
}
