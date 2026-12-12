using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>오프닝 연출 명령 `bg`·`vignette`(설계 141 §5.3·§5.4·§5.6).</summary>
    public class OpeningStageCommandsTests
    {
        private sealed class Target : IOpeningStageTarget
        {
            public OpeningVignette? Vignette;
            public string Background;
            public float Fade;
            public Action Done;
            public void SetVignette(OpeningVignette mode) => Vignette = mode;
            public void SetBackground(string key, float fadeSeconds, Action onDone) { Background = key; Fade = fadeSeconds; Done = onDone; }
            public bool? Covered;
            public void SetCurtain(bool covered, float seconds, Action onDone) { Covered = covered; Fade = seconds; Done = onDone; }
            public void ResetStage() { }
        }

        private readonly List<string> warnings = new();
        private OpeningStageCommandRouter Router() => new(warnings.Add);

        [SetUp]
        public void SetUp() => warnings.Clear();

        [TestCase("bg", "forest", true)]
        [TestCase("bg", "forest 1.5", true)]
        [TestCase("bg", "forest x", false)]
        [TestCase("bg", "", false)]
        [TestCase("fade", "out 4", true)]
        [TestCase("fade", "in 0.5", true)]
        [TestCase("fade", "out", false)]
        [TestCase("fade", "up 4", false)]
        [TestCase("fade", "in -1", false)]
        [TestCase("vignette", "pulse", true)]
        [TestCase("vignette", "red", true)]
        [TestCase("vignette", "off", true)]
        [TestCase("vignette", "blue", false)]
        public void Validate(string name, string args, bool ok)
        {
            Assert.IsTrue(OpeningStageCommands.IsKnown(name));
            var list = new List<string>(args.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            Assert.AreEqual(ok, OpeningStageCommands.IsValid(name, list));
        }

        [Test]
        public void Vignette_GoesToTarget()
        {
            var router = Router();
            var target = new Target();
            router.Enter(target);
            router.Vignette("red");
            Assert.AreEqual(OpeningVignette.Red, target.Vignette);
        }

        [Test]
        public void Background_WaitsForFade()
        {
            var router = Router();
            var target = new Target();
            router.Enter(target);
            var routine = router.Background("forest", 2f);
            Assert.IsTrue(routine.MoveNext());
            Assert.AreEqual("forest", target.Background);
            Assert.AreEqual(2f, target.Fade);
            Assert.IsTrue(routine.MoveNext());
            target.Done();
            Assert.IsFalse(routine.MoveNext());
        }

        [Test]
        public void Fade_WaitsUntilCurtainDone()
        {
            var router = Router();
            var target = new Target();
            router.Enter(target);
            var routine = router.Fade("out", 4f);
            Assert.IsTrue(routine.MoveNext());
            Assert.AreEqual(true, target.Covered);
            Assert.AreEqual(4f, target.Fade);
            target.Done();
            Assert.IsFalse(routine.MoveNext());
            router.Fade("in", 4f).MoveNext();
            Assert.AreEqual(false, target.Covered);
        }

        [Test]
        public void NoTarget_WarnsAndContinues()
        {
            var router = Router();
            router.Vignette("red");
            Assert.IsFalse(router.Background("forest", 1f).MoveNext());
            Assert.AreEqual(2, warnings.Count);
            var target = new Target();
            router.Enter(target);
            router.Exit(target);
            router.Vignette("off");
            Assert.AreEqual(3, warnings.Count);
        }
    }
}
