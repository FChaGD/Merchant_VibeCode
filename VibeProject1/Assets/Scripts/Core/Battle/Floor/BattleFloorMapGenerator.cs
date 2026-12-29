using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>바닥 배치 맵 생성 조정 값(기획 119 §4.1·§6-2). 바닥 세트 데이터가 인스펙터 값을 담아 넘긴다.</summary>
    public readonly struct BattleFloorGenerationSettings
    {
        public int DirtCount { get; }
        public float DirtRatio { get; }
        public float ClusterTiles { get; }
        public float DetailTiles { get; }
        public float DetailStrength { get; }

        public BattleFloorGenerationSettings(int dirtCount, float dirtRatio, float clusterTiles, float detailTiles, float detailStrength)
        {
            DirtCount = dirtCount;
            DirtRatio = dirtRatio;
            ClusterTiles = clusterTiles;
            DetailTiles = detailTiles;
            DetailStrength = detailStrength;
        }
    }

    /// <summary>
    /// 노이즈 → 꼭짓점 재질 판정(Docs/설계/121번 §4.2). 흙이 아닌 곳은 모두 같은 풀밭이다(기획 164 §4-1).
    /// 경계 모양과 그림 변형은 셰이더가 정한다.
    /// 비율 경계는 노이즈 값이 아니라 맵 안 표본의 분위수로 자른다 - 펄린 값 분포가 고르지 않아 값으로 자르면 비율이 어긋난다.
    /// 흙 그림이 0장이면 흙을 만들지 않는다 - 셰이더가 빈 배열을 읽지 않게.
    /// </summary>
    public static class BattleFloorMapGenerator
    {
        // 노이즈 시작 위치 범위 - Mathf.PerlinNoise는 큰 좌표에서 정밀도가 떨어진다.
        private const float OffsetRange = 1000f;

        public static BattleFloorMap Generate(int size, BattleFloorGenerationSettings settings, System.Random random)
        {
            if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
            if (random == null) throw new ArgumentNullException(nameof(random));

            var vertexCount = size + 1;
            var count = vertexCount * vertexCount;
            var dirtNoise = new NoiseField(settings, random);
            var seed = random.Next();

            var dirtValues = new float[count];
            for (var y = 0; y < vertexCount; y++)
            {
                for (var x = 0; x < vertexCount; x++)
                {
                    dirtValues[y * vertexCount + x] = dirtNoise.Sample(x, y);
                }
            }

            // 흙: 흙 노이즈 하위 DirtRatio 분위. 그림이 없으면 판정하지 않는다.
            var dirtRatio = settings.DirtCount > 0 ? Mathf.Clamp01(settings.DirtRatio) : 0f;
            var dirtCut = Quantile(dirtValues, dirtRatio);

            var flags = new byte[count];
            for (var i = 0; i < count; i++)
            {
                if (dirtRatio > 0f && dirtValues[i] < dirtCut) flags[i] = BattleFloorMap.DirtBit;
            }

            return new BattleFloorMap(size, flags, seed);
        }

        // 표본 중 하위 ratio 위치의 값. ratio 1이면 최댓값보다 큰 값을 돌려 전부 포함시킨다.
        private static float Quantile(float[] values, float ratio)
        {
            if (ratio >= 1f) return float.MaxValue;
            if (ratio <= 0f) return float.MinValue;
            var sorted = (float[])values.Clone();
            Array.Sort(sorted);
            return sorted[Mathf.Clamp(Mathf.FloorToInt(ratio * sorted.Length), 0, sorted.Length - 1)];
        }

        // 큰 노이즈(군집) + 작은 노이즈(경계 들쭉날쭉함) 2겹. 맵마다 시작 위치를 무작위로 바꾼다.
        private readonly struct NoiseField
        {
            private readonly float clusterX, clusterY, detailX, detailY;
            private readonly float clusterTiles, detailTiles, detailStrength;

            public NoiseField(BattleFloorGenerationSettings s, System.Random random)
            {
                clusterX = (float)random.NextDouble() * OffsetRange;
                clusterY = (float)random.NextDouble() * OffsetRange;
                detailX = (float)random.NextDouble() * OffsetRange;
                detailY = (float)random.NextDouble() * OffsetRange;
                clusterTiles = Mathf.Max(0.5f, s.ClusterTiles);
                detailTiles = Mathf.Max(0.5f, s.DetailTiles);
                detailStrength = Mathf.Clamp01(s.DetailStrength);
            }

            public float Sample(float x, float y)
            {
                var cluster = Mathf.PerlinNoise(clusterX + x / clusterTiles, clusterY + y / clusterTiles);
                var detail = Mathf.PerlinNoise(detailX + x / detailTiles, detailY + y / detailTiles);
                return cluster * (1f - detailStrength) + detail * detailStrength;
            }
        }
    }
}
