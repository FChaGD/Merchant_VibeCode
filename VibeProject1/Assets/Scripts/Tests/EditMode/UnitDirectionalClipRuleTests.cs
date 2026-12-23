using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>설계 127 §5.2·129 §5.1 - 좌우 판정과 대체 규칙(그 방향 전용 → 반대쪽 전용 반전 → 기본), 상태·방향 칸 이름.</summary>
    public class UnitDirectionalClipRuleTests
    {
        [Test]
        public void SideOf_LeftRightAndEqualIsRight()
        {
            Assert.AreEqual(UnitFacingSide.Left, UnitDirectionalClipRule.SideOf(new Vector2(0f, 0f), new Vector2(-1f, 5f)));
            Assert.AreEqual(UnitFacingSide.Right, UnitDirectionalClipRule.SideOf(new Vector2(0f, 0f), new Vector2(1f, -5f)));
            Assert.AreEqual(UnitFacingSide.Right, UnitDirectionalClipRule.SideOf(new Vector2(2f, 0f), new Vector2(2f, 3f)), "x 같음 = 오른쪽");
        }

        [TestCase(UnitFacingSide.Right, UnitDirectionalClip.Right, false)]
        [TestCase(UnitFacingSide.Left, UnitDirectionalClip.Left, false)]
        public void Choose_SameSideClipFirst(UnitFacingSide side, UnitDirectionalClip expected, bool flip)
        {
            Assert.AreEqual((expected, flip), UnitDirectionalClipRule.Choose(side, UnitArtFacing.Left, hasLeft: true, hasRight: true));
        }

        [TestCase(UnitFacingSide.Right, false, true, UnitDirectionalClip.Left)]
        [TestCase(UnitFacingSide.Left, true, false, UnitDirectionalClip.Right)]
        public void Choose_OppositeClipFlipped(UnitFacingSide side, bool hasRight, bool hasLeft, UnitDirectionalClip expected)
        {
            Assert.AreEqual((expected, true), UnitDirectionalClipRule.Choose(side, UnitArtFacing.Front, hasLeft, hasRight));
        }

        [TestCase(UnitFacingSide.Right, UnitArtFacing.Left, true, TestName = "Base_LeftFacing_RightTarget_Flips(궁수)")]
        [TestCase(UnitFacingSide.Left, UnitArtFacing.Left, false)]
        [TestCase(UnitFacingSide.Left, UnitArtFacing.Right, true)]
        [TestCase(UnitFacingSide.Right, UnitArtFacing.Right, false)]
        [TestCase(UnitFacingSide.Right, UnitArtFacing.Front, false, TestName = "Base_Front_NeverFlips_Right(검사·도적)")]
        [TestCase(UnitFacingSide.Left, UnitArtFacing.Front, false, TestName = "Base_Front_NeverFlips_Left(검사·도적)")]
        public void Choose_BaseClip(UnitFacingSide side, UnitArtFacing facing, bool flip)
        {
            Assert.AreEqual((UnitDirectionalClip.Base, flip), UnitDirectionalClipRule.Choose(side, facing, hasLeft: false, hasRight: false));
        }

        [TestCase(UnitAnimState.Idle, UnitDirectionalClip.Base, "Idle")]
        [TestCase(UnitAnimState.Idle, UnitDirectionalClip.Left, "Idle_Left")]
        [TestCase(UnitAnimState.Walk, UnitDirectionalClip.Right, "Walk_Right")]
        [TestCase(UnitAnimState.Walk, UnitDirectionalClip.Left, "Walk_Left")]
        [TestCase(UnitAnimState.Run, UnitDirectionalClip.Base, "Run")]
        [TestCase(UnitAnimState.Run, UnitDirectionalClip.Left, "Run_Left")]
        [TestCase(UnitAnimState.Attack, UnitDirectionalClip.Base, "Attack")]
        [TestCase(UnitAnimState.Attack, UnitDirectionalClip.Right, "Attack_Right")]
        public void StateOf_And_HashOf_MatchNames(UnitAnimState state, UnitDirectionalClip clip, string expected)
        {
            Assert.AreEqual(expected, UnitAnimatorNames.StateOf(state, clip));
            Assert.AreEqual(Animator.StringToHash(expected), UnitAnimatorNames.HashOf(state, clip));
            CollectionAssert.Contains(UnitAnimatorNames.States, expected, "공용 컨트롤러 상태 목록에 있어야 내보내기가 만든다");
        }

        [Test]
        public void BaseOf_StripsDirection()
        {
            Assert.AreEqual("Walk", UnitAnimatorNames.BaseOf("Walk_Left"));
            Assert.AreEqual("Idle", UnitAnimatorNames.BaseOf("Idle_Right"));
            Assert.AreEqual("Attack", UnitAnimatorNames.BaseOf("Attack"));
            Assert.IsTrue(UnitAnimatorNames.IsDirectional("Attack_Left"));
            Assert.IsFalse(UnitAnimatorNames.IsDirectional("Walk"));
            Assert.AreEqual(12, UnitAnimatorNames.States.Length, "대기·걷기·달리기·공격 × 기본·좌·우(설계 154)");
        }
    }
}
