using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 진영 색 - 캐릭터·마차/시설·투사체·대기 증원 뷰가 같이 곱한다. 예전에는 캐릭터 뷰의 상수를 다른 뷰가 열어 썼다(뷰끼리 결합, 설계 130 검진 5번).
    /// 흰 도형(그림 대체 도형·런타임 사각형)에 곱해 진영을 구분하고, 그림이 있는 유닛에는 곱하지 않는다(기획 122 5-1).
    /// </summary>
    internal static class BattleFactionColors
    {
        public static readonly Color Ally = new(0.3f, 0.5f, 1f, 1f);
        public static readonly Color Enemy = new(1f, 0.35f, 0.35f, 1f);

        public static Color Of(bool isAlly) => isAlly ? Ally : Enemy;
    }
}
