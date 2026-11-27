using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 배치 맵 → 스플랫 텍스처 픽셀(Docs/설계/121번 §4.4). 꼭짓점 1개 = 픽셀 1개라, 셰이더가 텍셀 중심을 꼭짓점에 맞춰 읽으면
    /// 하드웨어 쌍선형 필터가 곧 꼭짓점 보간이 된다. 픽셀 행 0 = 맵 vy 0(Texture2D.SetPixels32의 아래 행)과 방향을 맞춘다.
    /// Texture2D 생성은 매니저가 한다 - 이쪽은 Unity 오브젝트 없이 테스트한다.
    /// </summary>
    public static class BattleFloorSplat
    {
        public static Color32[] ToPixels(BattleFloorMap map)
        {
            var n = map.VertexCount;
            var pixels = new Color32[n * n];
            for (var vy = 0; vy < n; vy++)
            {
                for (var vx = 0; vx < n; vx++)
                {
                    pixels[vy * n + vx] = new Color32(
                        map.IsWeed(vx, vy) ? (byte)255 : (byte)0,
                        map.IsFlower(vx, vy) ? (byte)255 : (byte)0,
                        map.IsDirt(vx, vy) ? (byte)255 : (byte)0,
                        255);
                }
            }
            return pixels;
        }
    }
}
