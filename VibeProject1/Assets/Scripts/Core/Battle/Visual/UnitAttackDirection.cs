using UnityEngine;

namespace Game.Core
{
    /// <summary>공격 클립 그림이 향한 방향. 라이브러리 항목에 기본 공격 클립 기준으로 적는다(직렬화 기본값 Front - 기존 항목은 반전 없음).</summary>
    public enum UnitArtFacing { Front, Left, Right }

    public enum UnitAttackSide { Left, Right }

    /// <summary>재생할 공격 슬롯 - 공용 컨트롤러의 Attack(기본)·Attack_Left·Attack_Right.</summary>
    public enum UnitAttackClip { Base, Left, Right }

    /// <summary>
    /// 공격 방향 판정과 클립 선택(설계 127 §5.2). 대체 규칙(대상 쪽 전용 → 반대쪽 전용 반전 → 기본, 기본은 그림 방향이 반대쪽일 때만 반전)을
    /// 뷰·Animator와 떼어 EditMode로 검증한다. 위·아래는 구분하지 않는다(좌우 2칸 확정).
    /// </summary>
    public static class UnitAttackDirection
    {
        // x가 같으면 오른쪽 - 정면 그림이면 어느 쪽이든 결과가 같고, 한쪽으로 정해 두어야 공격마다 흔들리지 않는다.
        public static UnitAttackSide SideOf(Vector2 attacker, Vector2 target) =>
            target.x < attacker.x ? UnitAttackSide.Left : UnitAttackSide.Right;

        public static (UnitAttackClip clip, bool flip) Choose(UnitAttackSide side, UnitArtFacing baseFacing, bool hasLeft, bool hasRight)
        {
            var hasSame = side == UnitAttackSide.Left ? hasLeft : hasRight;
            var hasOpposite = side == UnitAttackSide.Left ? hasRight : hasLeft;
            var same = side == UnitAttackSide.Left ? UnitAttackClip.Left : UnitAttackClip.Right;
            var opposite = side == UnitAttackSide.Left ? UnitAttackClip.Right : UnitAttackClip.Left;
            if (hasSame) return (same, false);
            if (hasOpposite) return (opposite, true);
            var oppositeFacing = side == UnitAttackSide.Left ? UnitArtFacing.Right : UnitArtFacing.Left;
            return (UnitAttackClip.Base, baseFacing == oppositeFacing);
        }
    }
}
