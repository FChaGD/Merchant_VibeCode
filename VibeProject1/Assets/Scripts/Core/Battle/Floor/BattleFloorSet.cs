using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 바닥 세트 1개(기획 119 §5, Docs/설계/121번 §3) - 분류별 텍스처 배열·경계 노이즈·바닥 머티리얼과 배치·셰이더 조정 값을 한 데이터로 묶는다.
    /// 이후 지역마다 다른 세트를 연결할 수 있게 데이터 단위로 둔다(이번 범위는 1개). 텍스처·머티리얼은 인스톨러가 채우고, 조정 값은 인스펙터에서 관리한다
    /// (기획 119 §6-2). 그림 장 수는 배열 깊이에서 읽는다 - 장 수를 따로 적어 두면 띠를 다시 만들 때 어긋난다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Battle Floor Set", fileName = "BattleFloorSet")]
    public sealed class BattleFloorSet : ScriptableObject
    {
        private static readonly int GrassArrId = Shader.PropertyToID("_GrassArr");
        private static readonly int DirtArrId = Shader.PropertyToID("_DirtArr");
        private static readonly int EdgeNoiseId = Shader.PropertyToID("_EdgeNoise");
        private static readonly int CountsId = Shader.PropertyToID("_Counts");
        private static readonly int HexScaleId = Shader.PropertyToID("_HexScale");
        private static readonly int HexSharpId = Shader.PropertyToID("_HexSharp");
        private static readonly int DirtAmpId = Shader.PropertyToID("_DirtAmp");
        private static readonly int DirtWidthId = Shader.PropertyToID("_DirtWidth");
        private static readonly int DirtRimId = Shader.PropertyToID("_DirtRim");
        private static readonly int ToneDarkId = Shader.PropertyToID("_ToneDark");
        private static readonly int ToneLightId = Shader.PropertyToID("_ToneLight");
        private static readonly int ToneCutId = Shader.PropertyToID("_ToneCut");
        private static readonly int GrassBrightnessId = Shader.PropertyToID("_GrassBrightness");
        // 얼룩 값(0~1)이 절대 넘지 못하는 기준 - 해당 색을 끈다.
        private const float NeverDark = -1f;
        private const float NeverLight = 2f;

        [Header("텍스처")]
        [SerializeField] private Texture2DArray grass;
        [SerializeField] private Texture2DArray dirt;
        [SerializeField] private Texture2D edgeNoise;
        [SerializeField] private Material material;

        [Header("비율(꼭짓점 기준)")]
        [SerializeField, Range(0f, 1f)] private float dirtRatio = 0.15f;

        [Header("노이즈(칸 단위)")]
        [Tooltip("군집 지름 - 같은 분류 덩어리 하나가 걸치는 칸 수")]
        [SerializeField] private float clusterTiles = 6f;
        [Tooltip("작은 노이즈 크기 - 경계를 들쭉날쭉하게 한다")]
        [SerializeField] private float detailTiles = 2f;
        [SerializeField, Range(0f, 1f)] private float detailStrength = 0.3f;

        [Header("셰이더(Docs/설계/121번 §5.6)")]
        [Tooltip("육각 무작위 샘플링 격자 크기(칸) - 잔디")]
        [SerializeField] private float hexScale = 0.6f;
        [Tooltip("육각 섞임 날카로움 - 높을수록 섞이는 구간이 좁고 대비가 유지된다")]
        [SerializeField] private float hexSharpness = 6f;
        [SerializeField] private float dirtEdgeNoise = 0.6f;
        [Tooltip("흙 경계 폭(칸) - 기본 3/256 = 이전 흙 경계 그림과 같은 값")]
        [SerializeField] private float dirtEdgeWidth = 3f / 256f;
        [SerializeField, Range(0f, 1f)] private float dirtRimDarkness = 0.25f;

        [Header("풀밭 색 얼룩(Docs/설계/167번 §5) - 색·비율·밝기는 다음 전투, 노이즈는 다음 상행부터")]
        [Tooltip("어두운 초록 - 기본색에 곱하는 값(R, G, B)")]
        [SerializeField] private Vector3 darkTone = new(0.84f, 0.90f, 0.97f);
        [Tooltip("밝은 초록 - 기본색에 곱하는 값(R, G, B)")]
        [SerializeField] private Vector3 lightTone = new(1.13f, 1.07f, 0.90f);
        [SerializeField, Range(0f, 1f)] private float darkRatio = 0.3f;
        [SerializeField, Range(0f, 1f)] private float lightRatio = 0.3f;
        [Tooltip("얼룩 윤곽을 흔드는 세기 - 0이면 2m 간격으로 꺾인 직선이 드러난다")]
        [SerializeField, Range(0f, 0.3f)] private float toneEdgeNoise = 0.08f;
        [Tooltip("바닥 잔디 그림에만 곱하는 밝기 - 서 있는 풀잎과 밝기를 맞춘다")]
        [SerializeField, Min(0f)] private float floorBrightness = 1.08f;
        [Tooltip("큰 노이즈 크기(칸) - 얼룩 덩어리 크기")]
        [SerializeField] private float toneClusterTiles = 7f;
        [Tooltip("작은 노이즈 크기(칸) - 얼룩 윤곽의 굴곡")]
        [SerializeField] private float toneDetailTiles = 2.7f;
        [SerializeField, Range(0f, 1f)] private float toneDetailStrength = 0.28f;

        public Material Material => material;

        public bool IsUsable => grass != null && grass.depth > 0 && material != null;

        public BattleFloorGenerationSettings Settings => new(Depth(dirt), dirtRatio, clusterTiles, detailTiles, detailStrength,
            toneClusterTiles, toneDetailTiles, toneDetailStrength);

        /// <summary>텍스처·장 수·조정 값을 머티리얼(뷰의 복사본)에 넣는다. 매 전투 호출 - Play 중 인스펙터 조정이 다음 전투에 반영된다.</summary>
        public void ApplyTo(Material target)
        {
            if (grass != null) target.SetTexture(GrassArrId, grass);
            if (dirt != null) target.SetTexture(DirtArrId, dirt);
            if (edgeNoise != null) target.SetTexture(EdgeNoiseId, edgeNoise);
            target.SetVector(CountsId, new Vector4(Depth(grass), Depth(dirt), 0f, 0f));
            target.SetFloat(HexScaleId, Mathf.Max(0.05f, hexScale));
            target.SetFloat(HexSharpId, Mathf.Max(1f, hexSharpness));
            target.SetFloat(DirtAmpId, dirtEdgeNoise);
            target.SetFloat(DirtWidthId, Mathf.Max(1e-4f, dirtEdgeWidth));
            target.SetFloat(DirtRimId, dirtRimDarkness);
            target.SetFloat(GrassBrightnessId, ToLinear(floorBrightness));
            ApplyTonesTo(target);
        }

        /// <summary>풀이 바닥과 같은 흙 경계·색 얼룩을 쓰도록 공용 값만 넣는다(Docs/설계/165번 §4, 167번 §5).</summary>
        public void ApplySharedTo(Material target)
        {
            if (edgeNoise != null) target.SetTexture(EdgeNoiseId, edgeNoise);
            target.SetFloat(DirtAmpId, dirtEdgeNoise);
            ApplyTonesTo(target);
        }

        /// <summary>배치 맵이 없을 때 얼룩을 끈다 - 빈 스플랫의 0은 "가장 어두운 쪽"으로 읽혀 풀밭 전체가 어두워진다.</summary>
        public static void DisableTonesOn(Material target) => target.SetVector(ToneCutId, new Vector4(NeverDark, NeverLight, 0f, 0f));

        private void ApplyTonesTo(Material target)
        {
            target.SetVector(ToneDarkId, ToLinear(darkTone));
            target.SetVector(ToneLightId, ToLinear(lightTone));
            var light = Mathf.Min(lightRatio, 1f - darkRatio);
            target.SetVector(ToneCutId, new Vector4(darkRatio > 0f ? darkRatio : NeverDark, light > 0f ? 1f - light : NeverLight, toneEdgeNoise, 0f));
        }

        // 인스펙터 값은 그림 색(감마)에 곱하는 배율인데 셰이더는 선형 값에 곱한다 - 변환하지 않으면 색 차이가 의도의 절반 이하로 줄어든다.
        private static float ToLinear(float gammaScale) => Mathf.Pow(Mathf.Max(0f, gammaScale), 2.2f);
        private static Vector4 ToLinear(Vector3 gammaScale) => new(ToLinear(gammaScale.x), ToLinear(gammaScale.y), ToLinear(gammaScale.z), 1f);

        private static int Depth(Texture2DArray array) => array != null ? array.depth : 0;
    }
}
