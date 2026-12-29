using UnityEngine;

namespace Game.Core
{
    /// <summary>그 자리에 드리운 그늘의 진하기를 읽는 창구(Docs/설계/169번 §3). 유닛 뷰가 바닥 뷰의 다른 조작을 알 필요가 없게 읽기만 연다.</summary>
    public interface IGroundShade
    {
        /// <summary>0 = 밝음. 값만큼 어둡게 곱한다. 단계로 끊겨 있어 대부분의 프레임에서 같은 값이다.</summary>
        float ShadeAt(Vector2 worldPosition);
    }
}
