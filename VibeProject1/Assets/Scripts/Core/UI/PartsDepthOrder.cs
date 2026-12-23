using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 파츠를 그리는 순서(뒤 → 앞) - 루트 공간 깊이(z)가 클수록 뒤, 같은 깊이는 원래 순서. 전투는 가져오기가 같은 순서로 기록한 정렬 순서로 그린다.
    /// 정비창 표시와 반투명 합성이 같은 순서를 쓰도록 한곳에 둔다.
    /// </summary>
    internal static class PartsDepthOrder
    {
        // 파츠가 20~29개라 삽입 정렬로 충분하다 - 매 프레임 불려도 할당이 없게 배열은 호출한 쪽이 넘긴다.
        public static void Sort(SpriteRenderer[] renderers, Matrix4x4 toRoot, float[] depth, int[] order)
        {
            for (var i = 0; i < renderers.Length; i++)
            {
                depth[i] = toRoot.MultiplyPoint3x4(renderers[i].transform.position).z;
                var j = i - 1;
                for (; j >= 0 && depth[order[j]] < depth[i]; j--) order[j + 1] = order[j];
                order[j + 1] = i;
            }
        }
    }
}
