using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>해금 판정(설계 137 §5.3·§6.2) - 빈 조건은 미정이라 충족되지 않고, 장소 없는 문맥이라 장소 조건은 거짓이다.</summary>
    public class UnlockEvaluatorTests
    {
        private EncounterHistory history;
        private UnlockState state;
        private readonly EncounterConditionRegistry registry = EncounterConditionRegistry.CreateDefault();

        [SetUp]
        public void SetUp()
        {
            history = new EncounterHistory();
            state = new UnlockState();
            state.SetMode(UnlockMode.Conditional);
        }

        private static UnlockRow Row(string key, string condition) => new UnlockRow { Id = 1, Key = key, Condition = condition };

        private List<string> Run(params UnlockRow[] rows) =>
            UnlockEvaluator.NewlySatisfied(rows, state, registry, EncounterConditionContextFactory.CreateGlobal(new GameDate(0), history));

        [Test]
        public void EmptyCondition_NeverSatisfied()
        {
            Assert.That(Run(Row(UnlockKeys.Departure, ""), Row(UnlockKeys.Date, null)), Is.Empty);
        }

        [Test]
        public void FlagCondition_SatisfiedWhenFlagSet()
        {
            var row = Row(UnlockKeys.ManualTalk, "flag:opening_done");
            Assert.That(Run(row), Is.Empty);
            history.SetFlag("opening_done", true);
            Assert.That(Run(row), Is.EqualTo(new[] { UnlockKeys.ManualTalk }));
        }

        [Test]
        public void PlaceCondition_FalseInGlobalContext()
        {
            Assert.That(Run(Row(UnlockKeys.Departure, "to:4"), Row(UnlockKeys.Date, "progress:0.5")), Is.Empty);
        }

        [Test]
        public void AlreadyUnlocked_NotReturned()
        {
            history.SetFlag("a", true);
            state.TryUnlock(UnlockKeys.ManualTalk);
            Assert.That(Run(Row(UnlockKeys.ManualTalk, "flag:a")), Is.Empty);
        }
    }
}
