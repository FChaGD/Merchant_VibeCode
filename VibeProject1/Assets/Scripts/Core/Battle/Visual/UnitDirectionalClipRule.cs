using UnityEngine;

namespace Game.Core
{
    /// <summary>기본 클립 그림이 향한 방향. 라이브러리 항목에 상태(대기·걷기·공격)별 기본 클립 기준으로 적는다(직렬화 기본값 Front - 기존 항목은 반전 없음).</summary>
    public enum UnitArtFacing { Front, Left, Right }

    public enum UnitFacingSide { Left, Right }

    /// <summary>재생할 방향 칸 - 상태마다 기본·_Left·_Right(예: Walk·Walk_Left·Walk_Right).</summary>
    public enum UnitDirectionalClip { Base, Left, Right }

    /// <summary>
    /// 방향 판정과 클립 선택(설계 127 §5.2, 129 §5.1에서 대기·걷기까지 확장). 대체 규칙(그 방향 전용 → 반대쪽 전용 반전 → 기본, 기본은 그림 방향이
    /// 반대쪽일 때만 반전)을 뷰·Animator와 떼어 EditMode로 검증한다. 전투 뷰와 정비창이 같은 규칙을 쓴다. 위·아래는 구분하지 않는다(좌우 2칸 확정).
    /// </summary>
    public static class UnitDirectionalClipRule
    {
        // x가 같으면 오른쪽 - 정면 그림이면 어느 쪽이든 결과가 같고, 한쪽으로 정해 두어야 공격마다 흔들리지 않는다.
        public static UnitFacingSide SideOf(Vector2 attacker, Vector2 target) =>
            target.x < attacker.x ? UnitFacingSide.Left : UnitFacingSide.Right;

        public static (UnitDirectionalClip clip, bool flip) Choose(UnitFacingSide side, UnitArtFacing baseFacing, bool hasLeft, bool hasRight)
        {
            var hasSame = side == UnitFacingSide.Left ? hasLeft : hasRight;
            var hasOpposite = side == UnitFacingSide.Left ? hasRight : hasLeft;
            var same = side == UnitFacingSide.Left ? UnitDirectionalClip.Left : UnitDirectionalClip.Right;
            var opposite = side == UnitFacingSide.Left ? UnitDirectionalClip.Right : UnitDirectionalClip.Left;
            if (hasSame) return (same, false);
            if (hasOpposite) return (opposite, true);
            var oppositeFacing = side == UnitFacingSide.Left ? UnitArtFacing.Right : UnitArtFacing.Left;
            return (UnitDirectionalClip.Base, baseFacing == oppositeFacing);
        }
    }
}
