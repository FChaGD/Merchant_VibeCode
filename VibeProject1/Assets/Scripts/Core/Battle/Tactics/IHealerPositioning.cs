using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 치유사 위치잡이(기획 156 §5). IPositioningStrategy와 나눈 이유: 공격 유닛은 "표적" 하나만 보지만 치유사는 회복 대상·그 대상을 위협하는 적을
    /// 함께 봐야 하고, 회복 대상이 없을 때도 위치를 잡는다(§6-7).
    /// </summary>
    public interface IHealerPositioning
    {
        /// <summary>이 아군을 회복 대상으로 삼을 수 있는 자리인지 - 자리 사수만 배치 위치 기준으로 거른다.</summary>
        bool CanTarget(Vector2 homePosition, Vector2 allyPosition, float range);

        /// <param name="healTarget">회복 대상. 다친 아군이 없으면 null.</param>
        /// <param name="anchor">따라갈 아군 = 회복 대상, 없으면 가장 가까운 전투 아군. 그것도 없으면 null.</param>
        /// <param name="threat">anchor에 가장 가까운 적. 없으면 null.</param>
        Vector2 ComputeMoveTarget(Vector2 selfPosition, IDamageable healTarget, IDamageable anchor, IDamageable threat, float range, Vector2 homePosition);
    }
}
