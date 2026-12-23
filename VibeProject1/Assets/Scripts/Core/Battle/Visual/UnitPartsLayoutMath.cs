using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 파츠 하나의 리그 기준 변환을 정비창 상자 좌표로 옮긴다(설계 153 §6.3). 리그 원점 = 프레임 그림 기준점(몸 가운데) = 상자 중심, 1m = 상자 높이.
    /// 파츠 리그는 부모 노드에 회전·이동만 있고 크기는 잎(gfx)에만 있어 기울임이 생기지 않는다 - 그래서 2D 위치·각도·크기 세 값으로 충분하다.
    /// </summary>
    public static class UnitPartsLayoutMath
    {
        /// <param name="rigFromPart">파츠 노드의 리그 루트 기준 변환(리그 루트의 worldToLocal × 파츠 localToWorld).</param>
        /// <param name="pixelsPerMeter">상자 높이 ÷ 1m.</param>
        public static (Vector2 position, float rotationZ, Vector2 scale) ToBox(Matrix4x4 rigFromPart, float pixelsPerMeter)
        {
            Vector2 axisX = rigFromPart.GetColumn(0);
            Vector2 axisY = rigFromPart.GetColumn(1);
            var scale = new Vector2(axisX.magnitude, axisY.magnitude);
            // 행렬식이 음수면 한 축이 뒤집힌 것 - x 크기를 음수로 두고 각도는 뒤집기 전 x축으로 읽는다.
            if (axisX.x * axisY.y - axisX.y * axisY.x < 0f)
            {
                scale.x = -scale.x;
                axisX = -axisX;
            }
            var rotation = Mathf.Atan2(axisX.y, axisX.x) * Mathf.Rad2Deg;
            Vector2 position = rigFromPart.GetColumn(3);
            return (position * pixelsPerMeter, rotation, scale);
        }
    }
}
