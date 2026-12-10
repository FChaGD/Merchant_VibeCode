using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>회복 계산(설계 147 §5, 기획 146 §3.2·§3.3).</summary>
    public class HpRecoveryRulesTests
    {
        [Test]
        public void TryComputeCap_Damage_UsesPlanningExample()
        {
            // 기획 146 §3.3 예: 전투 전 80, 피해 40(→ 40), n = 50% → 60.
            Assert.IsTrue(HpRecoveryRules.TryComputeCap(80f, 40f, 50f, out var cap));
            Assert.AreEqual(60f, cap, 1e-4f);
        }

        [Test]
        public void TryComputeCap_NoDamage_ReturnsFalse()
        {
            Assert.IsFalse(HpRecoveryRules.TryComputeCap(80f, 80f, 50f, out _));
            Assert.IsFalse(HpRecoveryRules.TryComputeCap(80f, 90f, 50f, out _));
        }

        [Test]
        public void TryComputeCap_ZeroRate_CapIsHpAfter()
        {
            Assert.IsTrue(HpRecoveryRules.TryComputeCap(80f, 40f, 0f, out var cap));
            Assert.AreEqual(40f, cap, 1e-4f);
        }

        [Test]
        public void Step_AddsUpToCap()
        {
            Assert.AreEqual(45f, HpRecoveryRules.Step(40f, 60f, 5f), 1e-4f);
            Assert.AreEqual(60f, HpRecoveryRules.Step(58f, 60f, 5f), 1e-4f);
        }

        [Test]
        public void Step_AboveCap_Unchanged()
        {
            Assert.AreEqual(70f, HpRecoveryRules.Step(70f, 60f, 5f), 1e-4f);
        }

        [Test]
        public void InnRecovered_AddsRatioOfMax_ClampsToMax()
        {
            Assert.AreEqual(70f, HpRecoveryRules.InnRecovered(40f, 100f, 0.3f), 1e-4f);
            Assert.AreEqual(100f, HpRecoveryRules.InnRecovered(90f, 100f, 0.3f), 1e-4f);
        }
    }
}
