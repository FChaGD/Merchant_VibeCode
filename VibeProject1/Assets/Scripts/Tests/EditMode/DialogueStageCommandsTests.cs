using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>무대 연출 명령(설계 140 §5.2) - 표시 중인 무대로 보내고, 무대가 없거나 인자가 틀리면 경고만 하고 대본은 진행한다.</summary>
    public class DialogueStageCommandsTests
    {
        private sealed class Target : IDialogueStageCommandTarget
        {
            public readonly List<string> Calls = new();
            public void Stand(DialogueSide side, string speakerId, float brightnessPercent) => Calls.Add($"stand {side} {speakerId} {brightnessPercent}");
            public void Unstand(DialogueSide side) => Calls.Add($"unstand {side}");
            public void SetFrame(DialogueWindow frame) => Calls.Add($"frame {frame}");
            public void SetScale(DialogueSide side, float scale, float seconds) => Calls.Add($"scale {side} {scale} {seconds}");
        }

        private readonly List<string> warnings = new();

        [SetUp]
        public void ClearWarnings() => warnings.Clear();

        private DialogueStageCommandRouter Router() => new(warnings.Add);

        [Test]
        public void Stand_RoutesToCurrentStage()
        {
            var router = Router();
            var target = new Target();
            router.Enter(target);
            router.Stand("right", "ifine", 20);
            router.Unstand("right");
            CollectionAssert.AreEqual(new[] { "stand Right ifine 20", "unstand Right" }, target.Calls);
            Assert.IsEmpty(warnings);
        }

        [Test]
        public void Frame_RoutesToCurrentStage()
        {
            var router = Router();
            var target = new Target();
            router.Frame("narration");
            Assert.AreEqual(1, warnings.Count, "무대가 없으면 경고");
            router.Enter(target);
            router.Frame("narration");
            router.Frame("dialogue");
            router.Frame("box");
            CollectionAssert.AreEqual(new[] { "frame Narration", "frame Speech" }, target.Calls);
            Assert.AreEqual(2, warnings.Count);
        }

        [Test]
        public void StandScale_RoutesPercentAsRatio()
        {
            var router = Router();
            var target = new Target();
            router.Enter(target);
            router.StandScale("right", 50);
            router.StandScale("right", 100, 2f);
            router.StandScale("right", 0);
            CollectionAssert.AreEqual(new[] { "scale Right 0.5 0", "scale Right 1 2" }, target.Calls);
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void NoStage_WarnsAndContinues()
        {
            Router().Stand("left", "ifine");
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void Exit_StopsRouting_OnlyForSameTarget()
        {
            var router = Router();
            var first = new Target();
            var second = new Target();
            router.Enter(first);
            router.Enter(second);
            router.Exit(first);              // 이미 바뀐 무대의 늦은 종료는 무시
            router.Stand("center", "a");
            Assert.AreEqual(1, second.Calls.Count);
            router.Exit(second);
            router.Stand("center", "a");
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void BadSide_Warns()
        {
            var router = Router();
            var target = new Target();
            router.Enter(target);
            router.Stand("top", "a");
            Assert.IsEmpty(target.Calls);
            Assert.AreEqual(1, warnings.Count);
        }

        [TestCase("stand", "right ifine", true)]
        [TestCase("stand", "right ifine 20", true)]
        [TestCase("stand", "right", false)]
        [TestCase("stand", "top ifine", false)]
        [TestCase("stand", "right ifine 120", false)]
        [TestCase("unstand", "center", true)]
        [TestCase("unstand", "", false)]
        [TestCase("stand_scale", "right 20", true)]
        [TestCase("stand_scale", "right 100 2", true)]
        [TestCase("stand_scale", "right 100 1.5", true)]
        [TestCase("stand_scale", "right", false)]
        [TestCase("stand_scale", "right 0", false)]
        [TestCase("stand_scale", "top 20", false)]
        [TestCase("stand_scale", "right 20 -1", false)]
        [TestCase("frame", "narration", true)]
        [TestCase("frame", "dialogue", true)]
        [TestCase("frame", "plate", false)]
        [TestCase("frame", "", false)]
        public void Validate(string name, string args, bool ok)
        {
            Assert.IsTrue(DialogueStageCommands.IsKnown(name));
            var list = new List<string>(args.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
            Assert.AreEqual(ok, DialogueStageCommands.IsValid(name, list));
        }

        // 인물 등장 연출(설계 140 §6) - 연출이 끝날 때까지 대본이 기다린다.
        private sealed class Presenter : ICharacterIntroPresenter
        {
            public string Id;
            public System.Action Done;
            public bool IsAvailable => true;
            public void Play(string personId, System.Action onDone) { Id = personId; Done = onDone; }
        }

        [Test]
        public void Intro_WaitsUntilDone()
        {
            var router = Router();
            var presenter = new Presenter();
            router.BindIntro(presenter);
            var routine = router.Intro("ifine");
            Assert.IsTrue(routine.MoveNext(), "연출 중에는 대기");
            Assert.AreEqual("ifine", presenter.Id);
            Assert.IsTrue(routine.MoveNext());
            presenter.Done();
            Assert.IsFalse(routine.MoveNext());
        }

        [Test]
        public void Intro_NoPresenter_WarnsAndContinues()
        {
            var routine = Router().Intro("ifine");
            Assert.IsFalse(routine.MoveNext());
            Assert.AreEqual(1, warnings.Count);
        }

        [TestCase("ifine", true)]
        [TestCase("", false)]
        public void ValidateIntro(string args, bool ok)
        {
            var list = new List<string>(args.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
            Assert.AreEqual(ok, DialogueStageCommands.IsValid(DialogueStageCommands.Intro, list));
        }
    }
}
