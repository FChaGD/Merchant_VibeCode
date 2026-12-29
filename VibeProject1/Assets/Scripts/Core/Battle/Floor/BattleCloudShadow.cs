using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Core
{
    /// <summary>
    /// 필드 위를 흐르는 구름 그림자(Docs/설계/169번 §3). 바닥·풀 재질에 무늬와 위치를 넣고, 유닛에는 같은 데이터로 계산한 그늘을 알려 준다.
    /// 시작 위치를 바닥 배치에서 정한다 - 배틀 테스트는 배치 화면과 전투 시작 때 바닥을 각각 깔아서, 매번 뽑으면 시작 순간 구름이 튄다.
    /// </summary>
    internal sealed class BattleCloudShadow : IDisposable
    {
        // 무늬는 전투마다 같고 시작 위치와 방향만 다르다 - 한 장이 필드보다 넓어 같은 무늬로 보이지 않는다.
        private const int PatternSeed = 169;
        private static readonly int MapId = Shader.PropertyToID("_CloudMap");
        private static readonly int CloudId = Shader.PropertyToID("_Cloud");
        private static readonly int OffsetId = Shader.PropertyToID("_CloudOffset");

        private Material floor;
        private Material grass;
        // 항상 같은 그림이라 한 번만 만든다 - 바닥 뷰는 상행마다 새로 생겨서, 뷰마다 만들면 매번 첫 전투 시작이 끊긴다.
        private static byte[] ranks;
        private Texture2D texture;
        private Vector2 fieldMin;
        private Vector2 startOffset;
        private Vector2 travelled;
        private Vector2 velocity;
        private Vector2 cuts;
        private float uvPerMeter;
        private float shade;

        private Vector2 Offset => startOffset - travelled;

        /// <param name="settings">null이면 구름 없이 비운다.</param>
        /// <param name="grass">풀 재질. 풀이 없으면 null.</param>
        public void Configure(BattleCloudSettings settings, BattleFloorLayout layout, Vector2 windDirection, Vector2 fieldMin, Material floor, Material grass)
        {
            this.floor = floor;
            this.grass = grass;
            this.fieldMin = fieldMin;
            shade = settings != null ? settings.Shade : 0f;
            if (shade > 0f)
            {
                EnsurePattern();
                cuts = settings.Cuts;
                uvPerMeter = 1f / (settings.Size * BattleCloudMap.CloudsPerTile);
                velocity = windDirection * (settings.Speed * uvPerMeter);
                startOffset = layout != null ? StartOffset(layout.Map.Seed, layout.OriginX, layout.OriginY) : Vector2.zero;
            }
            Apply(floor);
            Apply(grass);
        }

        public void Advance(float deltaTime)
        {
            if (shade <= 0f || deltaTime <= 0f) return;
            travelled += velocity * deltaTime;
            // 오래 켜 두어도 소수부 정밀도가 줄지 않게 한 장 안으로 감는다.
            travelled = new Vector2(Mathf.Repeat(travelled.x, 1f), Mathf.Repeat(travelled.y, 1f));
            if (floor != null) floor.SetVector(OffsetId, Offset);
            if (grass != null) grass.SetVector(OffsetId, Offset);
        }

        /// <summary>셰이더의 CloudShade와 같은 판정 - 경계 1픽셀 폭만 없다.</summary>
        public float ShadeAt(Vector2 worldPosition)
        {
            if (shade <= 0f) return 0f;
            var value = BattleCloudMap.Sample(ranks, (worldPosition - fieldMin) * uvPerMeter + Offset);
            return value < cuts.x ? shade : value < cuts.y ? shade * 0.5f : 0f;
        }

        public void Dispose()
        {
            if (texture == null) return;
            if (Application.isPlaying) Object.Destroy(texture);
            else Object.DestroyImmediate(texture);
            texture = null;
        }

        internal static Vector2 StartOffset(int seed, int originX, int originY)
        {
            const int Steps = 1024;
            return new Vector2(
                BattleGrassWind.DirectionIndex(seed + 1, originX, originY, Steps),
                BattleGrassWind.DirectionIndex(seed + 2, originX, originY, Steps)) / Steps;
        }

        private void EnsurePattern()
        {
            ranks ??= BattleCloudMap.Build(PatternSeed);
            if (texture != null) return;
            texture = new Texture2D(BattleCloudMap.Size, BattleCloudMap.Size, TextureFormat.R8, false, true)
            {
                name = "BattleCloud", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat
            };
            texture.SetPixelData(ranks, 0);
            texture.Apply(false);
        }

        private void Apply(Material target)
        {
            if (target == null) return;
            target.SetVector(CloudId, new Vector4(uvPerMeter * BattleFloorGeometry.TileSize, shade, cuts.x, cuts.y));
            target.SetVector(OffsetId, Offset);
            if (shade > 0f) target.SetTexture(MapId, texture);
        }
    }
}
