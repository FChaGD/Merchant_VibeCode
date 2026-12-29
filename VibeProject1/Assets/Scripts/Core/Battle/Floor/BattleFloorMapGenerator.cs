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
        public float ToneClusterTiles { get; }
        public float ToneDetailTiles { get; }
        public float ToneDetailStrength { get; }

        public BattleFloorGenerationSettings(int dirtCount, float dirtRatio, float clusterTiles, float detailTiles, float detailStrength,
            float toneClusterTiles, float toneDetailTiles, float toneDetailStrength)
        {
            DirtCount = dirtCount;
            DirtRatio = dirtRatio;
            ClusterTiles = clusterTiles;
            DetailTiles = detailTiles;
            DetailStrength = detailStrength;
            ToneClusterTiles = toneClusterTiles;
            ToneDetailTiles = toneDetailTiles;
            ToneDetailStrength = toneDetailStrength;
        }
    }

    /// <summary>
    /// 노이즈 → 꼭짓점 재질 판정(Docs/설계/121번 §4.2). 흙이 아닌 곳은 모두 같은 풀밭이고(기획 164 §4-1),
    /// 색만 얼룩 값으로 나뉜다. 얼룩 값은 흙 자리에도 채운다 - 비우면 흙 경계의 풀이 이웃과 다른 색이 된다(Docs/설계/167번 §3).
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
            var dirtNoise = new NoiseField(settings.ClusterTiles, settings.DetailTiles, settings.DetailStrength, random);
            var seed = random.Next();
            // 흙·시드보다 뒤에 뽑는다 - 얼룩을 바꿔도 흙 배치는 그대로다.
            var toneNoise = new NoiseField(settings.ToneClusterTiles, settings.ToneDetailTiles, settings.ToneDetailStrength, random);

            var dirtValues = new float[count];
            var toneValues = new float[count];
            for (var y = 0; y < vertexCount; y++)
            {
                for (var x = 0; x < vertexCount; x++)
                {
                    dirtValues[y * vertexCount + x] = dirtNoise.Sample(x, y);
                    toneValues[y * vertexCount + x] = toneNoise.Sample(x, y);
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

            return new BattleFloorMap(size, flags, ToRanks(toneValues), seed);
        }

        // 값 → 표본 안 순위(0~255). 노이즈 값 분포가 고르지 않아도 "아래 30%"가 항상 30%가 된다.
        private static byte[] ToRanks(float[] values)
        {
            var order = new int[values.Length];
            for (var i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort((float[])values.Clone(), order);
            var ranks = new byte[values.Length];
            var last = Mathf.Max(1, values.Length - 1);
            for (var rank = 0; rank < order.Length; rank++) ranks[order[rank]] = (byte)Mathf.RoundToInt(rank * 255f / last);
            return ranks;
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

            public NoiseField(float cluster, float detail, float strength, System.Random random)
            {
                clusterX = (float)random.NextDouble() * OffsetRange;
                clusterY = (float)random.NextDouble() * OffsetRange;
                detailX = (float)random.NextDouble() * OffsetRange;
                detailY = (float)random.NextDouble() * OffsetRange;
                clusterTiles = Mathf.Max(0.5f, cluster);
                detailTiles = Mathf.Max(0.5f, detail);
                detailStrength = Mathf.Clamp01(strength);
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
