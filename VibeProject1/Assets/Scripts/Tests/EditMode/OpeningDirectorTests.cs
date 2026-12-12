using System;
using System.Collections.Generic;
using NUnit.Framework;
using FakeScreens = Game.Core.Tests.EventPresentationTargetTests.FakeScreens;

namespace Game.Core.Tests
{
    /// <summary>Hub 오프닝 진행(설계 141 §5.1·§5.2) - 대기 중일 때만 노드 Opening을 실행하고, 끝나면 대기를 지운다.</summary>
    public class OpeningDirectorTests
    {
        private sealed class Content : IEncounterContentReader
        {
            public IReadOnlyList<EventEntry> Events => Array.Empty<EventEntry>();
            public IReadOnlyList<EventEntry> EventsAt(EventPlace place) => Array.Empty<EventEntry>();
            public IReadOnlyList<DialogueEntry> Dialogues => Array.Empty<DialogueEntry>();
            public IReadOnlyList<PersonEntry> People => Array.Empty<PersonEntry>();
            public bool TryGetEvent(string id, out EventEntry entry) { entry = null; return false; }
            public bool TryGetDialogue(string id, out DialogueEntry entry) { entry = null; return false; }
            public bool TryGetPerson(string id, out PersonEntry entry) { entry = null; return false; }
        }

        private sealed class Runner : IDialogueScriptRunner
        {
            public string Node;
            public Action<bool> OnFinished;
            public bool IsRunning => OnFinished != null;
            public bool HasNode(string node) => true;
            public bool TryRun(string node, IDialoguePresentationTarget target, Action<bool> onFinished) { Node = node; OnFinished = onFinished; return true; }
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
            public OpeningVignette Vignette = OpeningVignette.Pulse;
            public void SetVignette(OpeningVignette mode) => Vignette = mode;
            public bool Dim = true;
            public void SetDialogueDim(bool shown) => Dim = shown;
            public bool UIHidden;
            public void SetUIHidden(bool hidden) => UIHidden = hidden;
            public Action FadeDone;
            public void SetBackground(string key, float fadeSeconds, Action onDone)
            {
                if (fadeSeconds > 0f) FadeDone = onDone;
                else onDone();
            }
            public bool Covered;
            public Action CurtainDone;
            public void SetCurtain(bool covered, float seconds, Action onDone)
            {
                Covered = covered;
                if (seconds > 0f) CurtainDone = onDone;
                else onDone?.Invoke();
            }
        }

        private Runner runner;
        private NewGameState state;
        private OpeningStageCommandRouter openingRouter;
        private EventEffectCommandRouter effects;
        private Notices notices;
        private Effects fx;
        private OpeningDirector director;
        private int completed;

        [SetUp]
        public void SetUp()
        {
            completed = 0;
            runner = new Runner();
            state = new NewGameState();
            openingRouter = new OpeningStageCommandRouter(_ => { });
            effects = new EventEffectCommandRouter();
            notices = new Notices();
            fx = new Effects();
            var history = new EncounterHistory();
            director = new OpeningDirector(new EventEncounterSources
            {
                Content = new Content(), History = history, HistoryWriter = history, Runner = runner, Router = effects,
            }, state, openingRouter);
            director.Completed += () => completed++;
            director.BindScreens(new OpeningScreens(new FakeScreens(), notices, fx));
        }

        [Test]
        public void NotPending_DoesNotStart()
        {
            Assert.IsFalse(director.TryStart());
            Assert.IsNull(runner.Node);
        }

        [Test]
        public void DialogueDim_OffOnlyWhileOpeningDialogue()
        {
            var screens = new OpeningScreens(new FakeScreens(), notices, fx);
            screens.ShowDialogue();
            Assert.IsFalse(fx.Dim, "아래에 배경만 있으면 필터가 없다");
            screens.HideDialogue();
            Assert.IsTrue(fx.Dim, "휴식 이벤트는 Hub 화면 위에 뜨므로 되돌린다");
        }

        [Test]
        public void BackgroundFade_WaitsForClickAfterFade()
        {
            var inner = new FakeScreens();
            var screens = new OpeningScreens(inner, notices, fx);
            var done = 0;
            screens.SetBackground("black", 0f, () => done++);
            Assert.AreEqual(1, done, "즉시 교체는 기다리지 않는다");
            screens.SetBackground("forest", 2f, () => done++);
            inner.RaiseClicked();
            fx.FadeDone();
            Assert.AreEqual(1, done, "전환 중 클릭은 무시하고, 전환이 끝나도 클릭을 기다린다");
            Assert.IsTrue(fx.UIHidden, "클릭 전까지 배경만 보인다");
            inner.RaiseClicked();
            inner.RaiseClicked();
            Assert.AreEqual(2, done);
            Assert.IsFalse(fx.UIHidden);
        }

        [Test]
        public void BackgroundFade_ClosesDialogue()
        {
            var inner = new FakeScreens();
            var screens = new OpeningScreens(inner, notices, fx);
            var stage = (EventPresentationTargetTests.FakeStage)inner.DialogueStage;
            screens.DialogueStage.SetVisible(true);
            screens.SetBackground("black", 0f, () => { });
            Assert.IsTrue(stage.Visible, "즉시 교체는 대사를 닫지 않는다");
            screens.SetBackground("forest", 2f, () => { });
            Assert.IsFalse(stage.Visible, "배경이 페이드되는 동안 배경만 보인다(기획 135 4행)");
        }

        [Test]
        public void CurtainFadeIn_ShowsStageWithEmptyWindowFirst()
        {
            var inner = new FakeScreens();
            var screens = new OpeningScreens(inner, notices, fx);
            var stage = (EventPresentationTargetTests.FakeStage)inner.DialogueStage;
            screens.SetCurtain(true, 4f, () => { });
            Assert.IsFalse(stage.Visible, "덮을 때는 건드리지 않는다");
            stage.Text = "이전 대사";
            screens.SetCurtain(false, 4f, () => { });
            Assert.IsTrue(stage.Visible, "걷히는 동안 일러스트가 보인다(148 14행)");
            Assert.AreEqual(string.Empty, stage.Text);
        }

        [Test]
        public void ResetStage_ClearsEffects_KeepsWorkingAfterDestroy()
        {
            var inner = new FakeScreens();
            var screens = new OpeningScreens(inner, notices, fx);
            screens.SetBackground("black", 0f, () => { });
            Assert.IsFalse(fx.Dim, "배경을 깔면 필터를 끈다");
            screens.SetCurtain(true, 0f, null);
            screens.ResetStage();
            Assert.IsFalse(fx.Covered);
            Assert.IsTrue(fx.Dim);
            Assert.AreEqual(OpeningVignette.Off, fx.Vignette);
            inner.IsAvailable = false;
            fx.Covered = true;
            screens.ResetStage();
            Assert.IsTrue(fx.Covered, "파괴된 화면을 건드리지 않는다");
        }

        [Test]
        public void FinishedAfterScreensDestroyed_DoesNotTouchScreens()
        {
            var inner = new FakeScreens();
            director.BindScreens(new OpeningScreens(inner, notices, fx));
            state.MarkOpeningPending();
            director.TryStart();
            inner.IsAvailable = false;   // Play 종료 때 화면이 먼저 파괴된다
            runner.Complete(true);
            Assert.AreEqual(OpeningVignette.Pulse, fx.Vignette, "파괴된 화면을 건드리지 않는다");
        }

        [Test]
        public void Pending_RunsOpeningNode_ThenClears()
        {
            state.MarkOpeningPending();
            Assert.IsTrue(director.TryStart());
            Assert.AreEqual(OpeningDirector.Node, runner.Node);
            Assert.IsTrue(director.IsRunning);

            openingRouter.Vignette("red");   // 실행 중에는 오프닝 화면이 명령을 받는다

            var resultDone = false;
            effects.PresentResult("쪽지 획득", () => resultDone = true);   // 효과 명령이 라우터를 거쳐 보내는 결과
            Assert.IsTrue(resultDone, "결과 줄 없이 바로 진행");
            Assert.IsEmpty(notices.Shown, "다음 대사 시작 때 띄운다");

            runner.Complete(true);
            Assert.IsFalse(state.OpeningPending);
            Assert.AreEqual(1, completed);
            CollectionAssert.AreEqual(new[] { "쪽지 획득" }, notices.Shown, "남은 안내는 끝에 띄운다");
            Assert.AreEqual(OpeningVignette.Off, fx.Vignette, "끝나면 비네팅 끔");
            Assert.IsFalse(director.TryStart(), "같은 세션 재방문 시 반복하지 않는다");
        }
    }
}
