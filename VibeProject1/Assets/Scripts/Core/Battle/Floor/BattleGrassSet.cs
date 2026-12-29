using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 풀 세트 1개(Docs/설계/165번 §3) - 그림 배열·머티리얼과 배치 조정 값. 바닥 세트와 나눈 이유: 배치 맵이 없는 배틀 테스트 씬도
    /// 풀은 깔아야 한다. 그림·머티리얼은 인스톨러가 채우고 조정 값은 인스펙터에서 관리한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Battle Grass Set", fileName = "BattleGrassSet")]
    public sealed class BattleGrassSet : ScriptableObject
    {
        private static readonly int ClumpArrId = Shader.PropertyToID("_ClumpArr");
        private static readonly int ClumpTopId = Shader.PropertyToID("_ClumpTop");
        private static readonly int ClumpAspectId = Shader.PropertyToID("_ClumpAspect");
        private static readonly int GridId = Shader.PropertyToID("_Grid");
        private static readonly int HeightId = Shader.PropertyToID("_HeightRange");
        private static readonly int PointHeightId = Shader.PropertyToID("_PointHeightRange");
        private static readonly int KindCountId = Shader.PropertyToID("_KindCount");
        private static readonly int KindRatioId = Shader.PropertyToID("_KindRatio");
        private static readonly int JitterId = Shader.PropertyToID("_Jitter");

        private static readonly int WindLeanId = Shader.PropertyToID("_WindLean");
        private static readonly int WindShapeId = Shader.PropertyToID("_WindShape");
        private static readonly int WindScaleId = Shader.PropertyToID("_WindScale");
        private static readonly int TrailId = Shader.PropertyToID("_Trail");
        private static readonly int TrailKeepId = Shader.PropertyToID("_TrailKeep");
        private static readonly int TrailEdgeId = Shader.PropertyToID("_TrailEdge");
        private static readonly int WindFlowId = Shader.PropertyToID("_WindFlow");
        private static readonly int GlintId = Shader.PropertyToID("_Glint");
        // 물결이 이 거리(m)를 지나는 동안의 변화로 반짝임을 판정한다 - 시간으로 재면 바람이 느릴수록 반짝임이 약해진다.
        private const float GlintLookbackMeters = 0.75f;
        // 그 사이 바람이 이만큼 세지면 반짝이기 시작하고, 폭만큼 더 세지면 최대가 된다(Docs/설계/169번 §5).
        private const float GlintRiseStart = 0.05f;
        private const float GlintRiseWidth = 0.15f;
        // 경계 노이즈 B 채널 한 장에 들어 있는 물결 수 - 인스펙터의 물결 크기(m)를 텍스처 배율로 바꿀 때 쓴다. 노이즈 그림을 바꾸면 다시 잰다.
        private const float WavesPerNoiseTile = 2.6f;
        // 작은 물결을 비스듬히·빠르게 흘려 큰 물결과 겹친 모양이 계속 달라지게 한다.
        private const float SmallWaveTurnDegrees = 20f;
        private const float SmallWaveSpeedRatio = 1.4f;

        [SerializeField] private Texture2DArray clumps;
        [SerializeField] private Material material;
        [Tooltip("눌린 자국을 그래픽카드에서 갱신하는 셰이더. 비면 CPU 방식을 쓴다")]
        [SerializeField] private Shader trailShader;

        [Header("간격(2m 칸 하나 기준)")]
        [Tooltip("가로줄 수 - 많을수록 유닛과의 앞뒤가 정확해지고 그리기 횟수가 늘어난다")]
        [SerializeField, Range(1, 16)] private int rowsPerTile = 16;
        [Tooltip("한 줄의 포기 수")]
        [SerializeField, Range(1, 32)] private int clumpsPerTile = 5;

        [Header("포기(m)")]
        [SerializeField] private float minHeight = 0.20f;
        [SerializeField] private float maxHeight = 0.32f;
        [SerializeField] private float horizontalJitter = 0.2f;
        [Tooltip("줄 간격의 절반(기본 0.0625)보다 작으면 가로줄 무늬가 드러난다")]
        [SerializeField] private float verticalJitter = 0.0625f;
        [Tooltip("일반 풀 위쪽 폭 비율 - 빈 모서리를 칠하지 않게 자른다(설계 165 §7.5). 그림의 잎 끝이 이 폭 안에 있어야 한다")]
        [SerializeField, Range(0.1f, 1f)] private float clumpTopWidth = 0.6f;

        [Header("포인트 풀(Docs/설계/166번) - 일반 풀 일부를 바꿔 낸다")]
        [Tooltip("넓은 잎·키 큰 풀이 나올 비율")]
        [SerializeField, Range(0f, 1f)] private float leafRatio = 0.02f;
        [Tooltip("꽃이 나올 비율")]
        [SerializeField, Range(0f, 1f)] private float flowerRatio = 0.01f;
        [SerializeField] private float pointMinHeight = 0.35f;
        [SerializeField] private float pointMaxHeight = 0.48f;
        [Tooltip("그림 배열 끝에서 꽃 앞에 놓인 넓은 잎·키 큰 풀 장 수")]
        [SerializeField, Min(0)] private int leafCount = 2;
        [Tooltip("그림 배열 맨 끝의 꽃 장 수")]
        [SerializeField, Min(0)] private int flowerCount = 5;

        [Header("바람(Docs/설계/168번 §6)")]
        [Tooltip("바람이 부는 방향 목록(도, 0 = 오른쪽, 90 = 위) - 전투마다 바닥 배치에 따라 하나를 고른다")]
        [SerializeField] private float[] windAngles = { -25f, -50f, 25f, 50f, -155f, -130f, 155f, 130f };
        [Tooltip("풀 끝이 밀리는 거리 ÷ 풀 높이. 0이면 바람을 끈다")]
        [SerializeField, Range(0f, 1f)] private float windStrength = 0.7f;
        [Tooltip("큰 물결 크기(m)")]
        [SerializeField, Min(0.5f)] private float bigWaveSize = 8f;
        [Tooltip("작은 물결 크기(m) - 큰 물결의 약수에 가까우면 무늬가 되풀이되어 보인다")]
        [SerializeField, Min(0.5f)] private float smallWaveSize = 3.7f;
        [Tooltip("물결(잎 끝 반짝임)이 지나가는 가장 느린 속도(m/초) - 전투마다 바닥 배치에 따라 두 값 사이에서 정해진다")]
        [SerializeField, Min(0f)] private float minWindSpeed = 1.5f;
        [Tooltip("물결이 지나가는 가장 빠른 속도(m/초)")]
        [SerializeField, Min(0f)] private float maxWindSpeed = 2.25f;
        [Tooltip("앞뒤로 부는 바람에 풀이 화면 위아래로 기우는 정도. 0이면 옆으로만 눕는다")]
        [SerializeField, Range(0f, 1f)] private float depthLean = 0.5f;
        [Tooltip("바람이 잔잔해도 풀 끝이 오가는 거리 ÷ 풀 높이. 0이면 끈다")]
        [SerializeField, Range(0f, 0.3f)] private float swayStrength = 0.06f;
        [Tooltip("상시 흔들림이 1초에 오가는 횟수(포기마다 ±20% 다르다)")]
        [SerializeField, Min(0f)] private float swaySpeed = 0.5f;
        [Tooltip("바람을 1초에 몇 장으로 끊어 그릴지 - 손그림 애니메이션 느낌. 0이면 끊지 않는다")]
        [SerializeField, Range(0, 60)] private int windFrames = 12;
        [Tooltip("바람에 막 눕는 풀잎 끝이 반짝이는 밝기. 0이면 끈다")]
        [SerializeField, Range(0f, 3f)] private float glintStrength = 1.8f;
        [Tooltip("반짝이는 포기의 비율 - 1에 가까우면 한 덩어리로 밝아져 구름처럼 보인다")]
        [SerializeField, Range(0f, 1f)] private float glintShare = 0.7f;

        [Header("캐릭터 반응(Docs/설계/168번 §5)")]
        [Tooltip("발(마차·시설은 몸 가장자리)에서 풀이 눕는 폭(m)")]
        [SerializeField, Min(0.1f)] private float pushReach = 0.7f;
        [Tooltip("발 주변 풀이 눕는 정도. 0이면 반응을 끈다")]
        [SerializeField, Range(0f, 0.9f)] private float pushStrength = 0.8f;
        [Tooltip("눌린 풀이 납작해지는 정도. 0이면 기울기만 한다")]
        [SerializeField, Range(0f, 0.9f)] private float pressFlatten = 0.7f;
        [Tooltip("가장 세게 눌린 풀에 남는 최소 높이(원래 높이 대비) - 낮추면 유닛 앞쪽 풀이 사라져 보인다")]
        [SerializeField, Range(0f, 1f)] private float pressMinHeight = 0.5f;
        [Tooltip("가장 세게 눌린 꽃에 남는 최소 높이(원래 높이 대비)")]
        [SerializeField, Range(0f, 1f)] private float pressMinFlowerHeight = 0.6f;
        [Tooltip("눌린 자리의 풀과 바닥이 어두워지는 정도. 0이면 색이 그대로라 자리가 잘 드러나지 않는다")]
        [SerializeField, Range(0f, 0.6f)] private float pressShade = 0.24f;
        [Tooltip("눌린 자리 경계의 폭 - 작을수록 또렷하고, 크면 그림자처럼 번진다")]
        [SerializeField, Range(0.02f, 0.8f)] private float pressEdge = 0.15f;
        [Tooltip("지나간 자국이 다시 서는 데 걸리는 시간(초)")]
        [SerializeField, Min(0.1f)] private float recoverSeconds = 1.5f;

        [Header("구름 그림자(Docs/설계/169번 §7)")]
        [SerializeField] private BattleCloudSettings clouds = new();

        public BattleCloudSettings Clouds => clouds;
        public Material Material => material;
        public Shader TrailShader => trailShader;
        public int RowsPerTile => Mathf.Max(1, rowsPerTile);
        public int ClumpsPerTile => Mathf.Max(1, clumpsPerTile);
        /// <summary>포인트 풀까지 포함한 최대 높이 - 화면 밖 판정이 일반 풀 높이만 보면 화면 아래 끝에서 꽃이 갑자기 사라진다.</summary>
        public float MaxHeight => Mathf.Max(CommonMaxHeight, HasPoints ? PointMaxHeight : 0f);
        public float VerticalJitter => verticalJitter;
        public float PushReach => pushReach;
        public float PushStrength => pushStrength;
        public float RecoverSeconds => recoverSeconds;
        /// <summary>줄 양 끝에서 포기 그림이 바닥 밖으로 나갈 수 있는 폭 - 화면 밖 판정이 끝 포기를 자르지 않게.</summary>
        public float HorizontalOverhang => horizontalJitter + MaxHeight * (Aspect * 0.5f + Mathf.Max(windStrength + swayStrength, pushStrength));
        /// <summary>안쪽으로 기운 풀이 화면에서 닿는 최대 높이 - 길이를 유지해도 원근 때문에 원래 높이를 조금 넘는다(셰이더 LeanTip의 최댓값).</summary>
        public float MaxScreenHeight => MaxHeight * Mathf.Sqrt(1f + depthLean * depthLean);

        public bool IsUsable => clumps != null && clumps.depth > 0 && material != null;

        private float CommonMaxHeight => Mathf.Max(minHeight, maxHeight);
        private float PointMaxHeight => Mathf.Max(pointMinHeight, pointMaxHeight);
        // 포인트 풀 그림이 붙기 전의 옛 배열이면 전부 일반 풀로 쓴다.
        private bool HasPoints => clumps != null && clumps.depth > leafCount + flowerCount;

        private float Aspect => clumps != null ? (float)clumps.width / clumps.height : 1f;

        /// <summary>그림·조정 값을 머티리얼(뷰의 복사본)에 넣는다. 매 전투 호출 - Play 중 인스펙터 조정이 다음 전투에 반영된다.</summary>
        public void ApplyTo(Material target)
        {
            target.SetTexture(ClumpArrId, clumps);
            var leaf = HasPoints ? leafCount : 0;
            var flower = HasPoints ? flowerCount : 0;
            // 장 수가 0인 종류는 비율도 0 - 셰이더가 없는 그림을 고르지 않게.
            var flowerShare = flower > 0 ? flowerRatio : 0f;
            target.SetVector(KindCountId, new Vector4(clumps.depth - leaf - flower, leaf, flower, 0f));
            target.SetVector(KindRatioId, new Vector4(leaf > 0 ? Mathf.Min(leafRatio, 1f - flowerShare) : 0f, flowerShare, 0f, 0f));
            target.SetVector(PointHeightId, new Vector4(pointMinHeight, PointMaxHeight, 0f, 0f));
            target.SetFloat(ClumpTopId, clumpTopWidth);
            target.SetFloat(ClumpAspectId, Aspect);
            target.SetVector(GridId, new Vector4(ClumpsPerTile, RowsPerTile, BattleFloorGeometry.TileSize, 0f));
            target.SetVector(HeightId, new Vector4(minHeight, CommonMaxHeight, 0f, 0f));
            target.SetVector(JitterId, new Vector4(horizontalJitter, verticalJitter, 0f, 0f));
        }

        /// <summary>눌린 자리 표현을 넣는다. 풀과 바닥 머티리얼에 같은 값을 넣어야 두 자국의 윤곽이 맞는다.</summary>
        public void ApplyTrailTo(Material target, int tilesPerAxis)
        {
            target.SetVector(TrailId, new Vector4(1f / Mathf.Max(1, tilesPerAxis), pushStrength, pressFlatten, pressShade));
            target.SetFloat(TrailEdgeId, pressEdge);
            target.SetVector(TrailKeepId, new Vector4(pressMinHeight, pressMinFlowerHeight, 0f, 0f));
        }

        /// <summary>이번 배치의 바람 방향 - 구름도 같은 쪽으로 흐른다.</summary>
        public Vector2 WindDirection(BattleFloorLayout layout) => BattleGrassWind.Direction(WindAngle(layout));

        private float WindAngle(BattleFloorLayout layout)
        {
            if (windAngles == null || windAngles.Length == 0) return 0f;
            return windAngles[layout != null ? BattleGrassWind.DirectionIndex(layout.Map.Seed, layout.OriginX, layout.OriginY, windAngles.Length) : 0];
        }

        /// <summary>이번 배치의 바람 속도(m/초). 배치가 없으면(null) 두 값의 가운데.</summary>
        public float WindSpeed(BattleFloorLayout layout)
            => Mathf.Lerp(minWindSpeed, maxWindSpeed, layout != null ? BattleGrassWind.Fraction(layout.Map.Seed + 5, layout.OriginX, layout.OriginY) : 0.5f);

        /// <summary>이번 배치의 바람을 넣는다. 배치가 없으면(null) 목록의 첫 방향.</summary>
        public void ApplyWindTo(Material target, BattleFloorLayout layout)
        {
            var angle = WindAngle(layout);
            var direction = BattleGrassWind.Direction(angle);
            target.SetVector(WindLeanId, new Vector4(direction.x, direction.y, windStrength, 0f));
            target.SetVector(GlintId, new Vector4(windStrength > 0f ? glintStrength : 0f, glintShare, GlintRiseStart, GlintRiseWidth));
            target.SetVector(WindShapeId, new Vector4(depthLean, swayStrength, swaySpeed, windFrames));

            var windSpeed = WindSpeed(layout);
            var bigScale = 1f / (Mathf.Max(0.5f, bigWaveSize) * WavesPerNoiseTile);
            var smallScale = 1f / (Mathf.Max(0.5f, smallWaveSize) * WavesPerNoiseTile);
            target.SetVector(WindScaleId, new Vector4(bigScale, smallScale, windSpeed > 0f ? GlintLookbackMeters / windSpeed : 0f, 0f));
            var big = direction * (windSpeed * bigScale);
            var small = BattleGrassWind.Direction(angle + SmallWaveTurnDegrees) * (windSpeed * SmallWaveSpeedRatio * smallScale);
            target.SetVector(WindFlowId, new Vector4(big.x, big.y, small.x, small.y));
        }
    }
}
