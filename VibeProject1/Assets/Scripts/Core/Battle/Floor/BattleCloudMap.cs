using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 구름 무늬 한 장(Docs/설계/169번 §3) - 상하좌우로 이어지는 노이즈를 순위(0~255)로 바꿔 담는다. 순위라서 문턱값이 곧 덮는 비율이 된다.
    /// 유닛은 CPU에서, 바닥·풀은 셰이더에서 같은 값을 읽어야 그늘 경계가 맞으므로 읽는 식도 텍스처의 쌍선형 반복 읽기와 같게 둔다.
    /// </summary>
    public static class BattleCloudMap
    {
        public const int Size = 256;
        /// <summary>한 장에 들어가는 구름 덩어리 수(한 변) - 최대 전장(92m)에서 무늬가 되풀이되지 않게 기본 크기 12m의 8배를 덮는다.</summary>
        public const int CloudsPerTile = 8;

        public static byte[] Build(int seed)
        {
            var raw = new float[Size * Size];
            var order = new int[raw.Length];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var i = y * Size + x;
                    raw[i] = Noise(x, y, CloudsPerTile, seed) + 0.35f * Noise(x, y, CloudsPerTile * 2, seed + 1) + 0.12f * Noise(x, y, CloudsPerTile * 4, seed + 2);
                    order[i] = i;
                }
            }
            Array.Sort(raw, order);
            var ranks = new byte[raw.Length];
            for (var i = 0; i < order.Length; i++) ranks[order[i]] = (byte)(i * 256L / order.Length);
            return ranks;
        }

        /// <summary>uv(1 = 한 장)의 순위 0~1. 범위 밖은 반복.</summary>
        public static float Sample(byte[] ranks, Vector2 uv)
        {
            var x = Mathf.Repeat(uv.x, 1f) * Size - 0.5f;
            var y = Mathf.Repeat(uv.y, 1f) * Size - 0.5f;
            var x0 = Mathf.FloorToInt(x);
            var y0 = Mathf.FloorToInt(y);
            var bottom = Mathf.Lerp(At(ranks, x0, y0), At(ranks, x0 + 1, y0), x - x0);
            var top = Mathf.Lerp(At(ranks, x0, y0 + 1), At(ranks, x0 + 1, y0 + 1), x - x0);
            return Mathf.Lerp(bottom, top, y - y0) / 255f;
        }

        private static float At(byte[] ranks, int x, int y) => ranks[(y & (Size - 1)) * Size + (x & (Size - 1))];

        // 주기 격자 위의 기울기 노이즈 - 격자 번호를 주기로 감아 가장자리가 이어진다.
        private static float Noise(int x, int y, int period, int seed)
        {
            var px = (x + 0.5f) * period / Size;
            var py = (y + 0.5f) * period / Size;
            var ix = Mathf.FloorToInt(px);
            var iy = Mathf.FloorToInt(py);
            var fx = px - ix;
            var fy = py - iy;
            var bottom = Mathf.Lerp(Corner(ix, iy, fx, fy, period, seed), Corner(ix + 1, iy, fx - 1f, fy, period, seed), Fade(fx));
            var top = Mathf.Lerp(Corner(ix, iy + 1, fx, fy - 1f, period, seed), Corner(ix + 1, iy + 1, fx - 1f, fy - 1f, period, seed), Fade(fx));
            return Mathf.Lerp(bottom, top, Fade(fy));
        }

        private static float Corner(int ix, int iy, float dx, float dy, int period, int seed)
        {
            var angle = BattleGrassWind.DirectionIndex(seed, ix % period, iy % period, 360) * Mathf.Deg2Rad;
            return Mathf.Cos(angle) * dx + Mathf.Sin(angle) * dy;
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    }
}
