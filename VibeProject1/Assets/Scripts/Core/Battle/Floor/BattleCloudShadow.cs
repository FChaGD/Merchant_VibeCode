using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 필드 위를 흐르는 구름 그림자(Docs/설계/169번 §3). 바닥·풀 재질에 무늬와 위치를 넣고, 유닛에는 같은 데이터로 계산한 그늘을 알려 준다.
    /// 시작 위치를 바닥 배치에서 정한다 - 배틀 테스트는 배치 화면과 전투 시작 때 바닥을 각각 깔아서, 매번 뽑으면 시작 순간 구름이 튄다.
    /// </summary>
    internal sealed class BattleCloudShadow
    {
        private const int OrientationCount = 8;
        private static readonly int MapId = Shader.PropertyToID("_CloudMap");
        private static readonly int CloudId = Shader.PropertyToID("_Cloud");
        private static readonly int OffsetId = Shader.PropertyToID("_CloudOffset");
        private static readonly int AxisId = Shader.PropertyToID("_CloudAxis");

        private Material floor;
        private Material grass;
        private int sheet;
        private int orientation;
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
                Pick(layout);
                cuts = settings.Cuts;
                uvPerMeter = 1f / (settings.Size * BattleCloudMap.CloudsPerTile);
                velocity = ToPattern(windDirection) * (settings.Speed * uvPerMeter);
            }
            Apply(floor);
            Apply(grass);
        }

        // 배치에서 정해 같은 바닥을 다시 깔아도 같은 구름이 된다.
        private void Pick(BattleFloorLayout layout)
        {
            sheet = 0;
            orientation = 0;
            startOffset = Vector2.zero;
            if (layout == null) return;
            var seed = layout.Map.Seed;
            sheet = BattleGrassWind.DirectionIndex(seed + 3, layout.OriginX, layout.OriginY, BattleCloudLibrary.Count);
            orientation = BattleGrassWind.DirectionIndex(seed + 4, layout.OriginX, layout.OriginY, OrientationCount);
            startOffset = StartOffset(seed, layout.OriginX, layout.OriginY);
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
            var value = BattleCloudMap.Sample(BattleCloudLibrary.Ranks(sheet), ToPattern((worldPosition - fieldMin) * uvPerMeter) + Offset);
            return value < cuts.x ? shade : value < cuts.y ? shade * 0.5f : 0f;
        }

        internal static Vector2 StartOffset(int seed, int originX, int originY)
        {
            const int Steps = 1024;
            return new Vector2(
                BattleGrassWind.DirectionIndex(seed + 1, originX, originY, Steps),
                BattleGrassWind.DirectionIndex(seed + 2, originX, originY, Steps)) / Steps;
        }

        // 무늬를 돌리거나 뒤집어 읽는 8가지(가로 반전·세로 반전·축 교환) - 새로 만들지 않고 4장을 32가지로 쓴다.
        private static (Vector2 x, Vector2 y) Axes(int orientation)
        {
            var signX = (orientation & 1) == 0 ? 1f : -1f;
            var signY = (orientation & 2) == 0 ? 1f : -1f;
            return (orientation & 4) == 0 ? (new Vector2(signX, 0f), new Vector2(0f, signY)) : (new Vector2(0f, signX), new Vector2(signY, 0f));
        }

        private Vector2 ToPattern(Vector2 world)
        {
            var (x, y) = Axes(orientation);
            return new Vector2(Vector2.Dot(world, x), Vector2.Dot(world, y));
        }

        private void Apply(Material target)
        {
            if (target == null) return;
            target.SetVector(CloudId, new Vector4(uvPerMeter * BattleFloorGeometry.TileSize, shade, cuts.x, cuts.y));
            target.SetVector(OffsetId, Offset);
            var (x, y) = Axes(orientation);
            target.SetVector(AxisId, new Vector4(x.x, x.y, y.x, y.y));
            if (shade > 0f) target.SetTexture(MapId, BattleCloudLibrary.Texture(sheet));
        }
    }
}
