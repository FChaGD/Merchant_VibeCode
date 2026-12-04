using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>
    /// 해금 재판정(설계 137 §6.4). 전부 해금 모드에선 판정을 돌리지 않고, 조건 모드에선 새로 열린 키마다 알림을 낸다.
    /// 해금 알림을 받은 쪽이 플래그를 세우면 같은 호출 안에서 한 번 더 판정한다 - 대본이 해금에 반응해 다음 단계를 여는 경우.
    /// </summary>
    public class UnlockRecalculatorTests
    {
        private EncounterHistory history;
        private UnlockState state;
        private List<UnlockRow> rows;
        private UnlockRecalculator recalculator;

        [SetUp]
        public void SetUp()
        {
            history = new EncounterHistory();
            state = new UnlockState();
            rows = new List<UnlockRow>
            {
                new() { Id = 1, Key = UnlockKeys.ManualTalk, Condition = "flag:a" },
                new() { Id = 2, Key = UnlockKeys.Date, Condition = "flag:b" },
            };
            recalculator = new UnlockRecalculator(state, () => rows, () => EncounterConditionContextFactory.CreateGlobal(new GameDate(0), history),
                EncounterConditionRegistry.CreateDefault());
        }

        [Test]
        public void AllUnlocked_DoesNotEvaluate()
        {
            history.SetFlag("a", true);
            var unlocked = new List<string>();
            recalculator.Unlocked += unlocked.Add;
            recalculator.Recalculate();
            Assert.That(unlocked, Is.Empty);
        }

        [Test]
        public void Conditional_UnlocksSatisfied_RaisesUnlockedAndChanged()
        {
            state.SetMode(UnlockMode.Conditional);
            history.SetFlag("a", true);
            var unlocked = new List<string>();
            var changed = 0;
            recalculator.Unlocked += unlocked.Add;
            recalculator.Changed += () => changed++;
            recalculator.Recalculate();
            Assert.That(unlocked, Is.EqualTo(new[] { UnlockKeys.ManualTalk }));
            Assert.That(changed, Is.EqualTo(1));
            Assert.That(state.IsUnlocked(UnlockKeys.ManualTalk), Is.True);
        }

        [Test]
        public void UnlockedHandlerSetsFlag_ReentrySecondPassUnlocksDependent()
        {
            state.SetMode(UnlockMode.Conditional);
            history.SetFlag("a", true);
            var calls = 0;
            recalculator.Unlocked += key =>
            {
                calls++;
                if (key == UnlockKeys.ManualTalk)
                {
                    history.SetFlag("b", true);
                    recalculator.Recalculate();
                }
            };
            recalculator.Recalculate();
            Assert.That(state.IsUnlocked(UnlockKeys.Date), Is.True);
            Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public void NoNewUnlock_NoChanged()
        {
            state.SetMode(UnlockMode.Conditional);
            var changed = 0;
            recalculator.Changed += () => changed++;
            recalculator.Recalculate();
            Assert.That(changed, Is.EqualTo(0));
        }
    }
}
