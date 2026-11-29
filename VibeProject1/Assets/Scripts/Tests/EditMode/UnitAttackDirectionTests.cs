using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>설계 127 §5.2 - 좌우 판정과 대체 규칙(대상 쪽 전용 → 반대쪽 전용 반전 → 기본).</summary>
    public class UnitAttackDirectionTests
    {
        [Test]
        public void SideOf_LeftRightAndEqualIsRight()
        {
            Assert.AreEqual(UnitAttackSide.Left, UnitAttackDirection.SideOf(new Vector2(0f, 0f), new Vector2(-1f, 5f)));
            Assert.AreEqual(UnitAttackSide.Right, UnitAttackDirection.SideOf(new Vector2(0f, 0f), new Vector2(1f, -5f)));
            Assert.AreEqual(UnitAttackSide.Right, UnitAttackDirection.SideOf(new Vector2(2f, 0f), new Vector2(2f, 3f)), "x 같음 = 오른쪽");
        }

        [TestCase(UnitAttackSide.Right, UnitAttackClip.Right, false)]
        [TestCase(UnitAttackSide.Left, UnitAttackClip.Left, false)]
        public void Choose_SameSideClipFirst(UnitAttackSide side, UnitAttackClip expected, bool flip)
        {
            Assert.AreEqual((expected, flip), UnitAttackDirection.Choose(side, UnitArtFacing.Left, hasLeft: true, hasRight: true));
        }

        [TestCase(UnitAttackSide.Right, false, true, UnitAttackClip.Left)]
        [TestCase(UnitAttackSide.Left, true, false, UnitAttackClip.Right)]
        public void Choose_OppositeClipFlipped(UnitAttackSide side, bool hasRight, bool hasLeft, UnitAttackClip expected)
        {
            Assert.AreEqual((expected, true), UnitAttackDirection.Choose(side, UnitArtFacing.Front, hasLeft, hasRight));
        }

        [TestCase(UnitAttackSide.Right, UnitArtFacing.Left, true, TestName = "Base_LeftFacing_RightTarget_Flips(궁수)")]
        [TestCase(UnitAttackSide.Left, UnitArtFacing.Left, false)]
        [TestCase(UnitAttackSide.Left, UnitArtFacing.Right, true)]
        [TestCase(UnitAttackSide.Right, UnitArtFacing.Right, false)]
        [TestCase(UnitAttackSide.Right, UnitArtFacing.Front, false, TestName = "Base_Front_NeverFlips_Right(검사·도적)")]
        [TestCase(UnitAttackSide.Left, UnitArtFacing.Front, false, TestName = "Base_Front_NeverFlips_Left(검사·도적)")]
        public void Choose_BaseClip(UnitAttackSide side, UnitArtFacing facing, bool flip)
        {
            Assert.AreEqual((UnitAttackClip.Base, flip), UnitAttackDirection.Choose(side, facing, hasLeft: false, hasRight: false));
        }
    }
}
