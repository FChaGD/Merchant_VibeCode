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
            AddNoise(raw, CloudsPerTile, 1f, seed);
            AddNoise(raw, CloudsPerTile * 2, 0.35f, seed + 1);
            AddNoise(raw, CloudsPerTile * 4, 0.12f, seed + 2);
            for (var i = 0; i < order.Length; i++) order[i] = i;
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
        // 격자점 방향은 미리 구해 둔다 - 픽셀마다 삼각함수를 부르면 첫 전투 시작이 눈에 띄게 끊긴다.
        private static void AddNoise(float[] target, int period, float weight, int seed)
        {
            var gradients = new Vector2[period * period];
            for (var i = 0; i < gradients.Length; i++)
            {
                var angle = BattleGrassWind.DirectionIndex(seed, i % period, i / period, 360) * Mathf.Deg2Rad;
                gradients[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            for (var y = 0; y < Size; y++)
            {
                var py = (y + 0.5f) * period / Size;
                var iy = (int)py;
                var fy = py - iy;
                var row = iy * period;
                var nextRow = (iy + 1) % period * period;
                var fadeY = Fade(fy);
                for (var x = 0; x < Size; x++)
                {
                    var px = (x + 0.5f) * period / Size;
                    var ix = (int)px;
                    var fx = px - ix;
                    var nextX = (ix + 1) % period;
                    var fadeX = Fade(fx);
                    var bottom = Mix(Dot(gradients[row + ix], fx, fy), Dot(gradients[row + nextX], fx - 1f, fy), fadeX);
                    var top = Mix(Dot(gradients[nextRow + ix], fx, fy - 1f), Dot(gradients[nextRow + nextX], fx - 1f, fy - 1f), fadeX);
                    target[y * Size + x] += weight * Mix(bottom, top, fadeY);
                }
            }
        }

        private static float Dot(in Vector2 gradient, float x, float y) => gradient.x * x + gradient.y * y;
        private static float Mix(float a, float b, float t) => a + (b - a) * t;
        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    }
}
