using NUnit.Framework;

namespace Game.Core.Tests
{
    public class UnitMovementClipRuleTests
    {
        [TestCase(UnitAnimState.Walk, true, true, UnitAnimState.Walk)]
        [TestCase(UnitAnimState.Walk, false, true, UnitAnimState.Run)]
        [TestCase(UnitAnimState.Walk, false, false, UnitAnimState.Walk)]
        [TestCase(UnitAnimState.Run, true, true, UnitAnimState.Run)]
        [TestCase(UnitAnimState.Run, true, false, UnitAnimState.Walk)]
        [TestCase(UnitAnimState.Run, false, false, UnitAnimState.Run)]
        [TestCase(UnitAnimState.Idle, false, false, UnitAnimState.Idle)]
        [TestCase(UnitAnimState.Attack, false, true, UnitAnimState.Attack)]
        public void Resolve(UnitAnimState requested, bool hasWalk, bool hasRun, UnitAnimState expected) =>
            Assert.AreEqual(expected, UnitMovementClipRule.Resolve(requested, hasWalk, hasRun));
    }
}
