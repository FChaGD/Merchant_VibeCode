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
        private static readonly int WeedArrId = Shader.PropertyToID("_WeedArr");
        private static readonly int FlowerArrId = Shader.PropertyToID("_FlowerArr");
        private static readonly int DirtArrId = Shader.PropertyToID("_DirtArr");
        private static readonly int EdgeNoiseId = Shader.PropertyToID("_EdgeNoise");
        private static readonly int CountsId = Shader.PropertyToID("_Counts");
        private static readonly int HexScaleId = Shader.PropertyToID("_HexScale");
        private static readonly int HexSharpId = Shader.PropertyToID("_HexSharp");
        private static readonly int DirtAmpId = Shader.PropertyToID("_DirtAmp");
        private static readonly int DirtWidthId = Shader.PropertyToID("_DirtWidth");
        private static readonly int DirtRimId = Shader.PropertyToID("_DirtRim");
        private static readonly int SoftAmpId = Shader.PropertyToID("_SoftAmp");
        private static readonly int SoftWidthId = Shader.PropertyToID("_SoftWidth");

        [Header("텍스처")]
        [SerializeField] private Texture2DArray grass;
        [SerializeField] private Texture2DArray weed;
        [SerializeField] private Texture2DArray flower;
        [SerializeField] private Texture2DArray dirt;
        [SerializeField] private Texture2D edgeNoise;
        [SerializeField] private Material material;

        [Header("비율(꼭짓점 기준, 잔디 계열은 흙과 별도 노이즈의 가중치)")]
        [SerializeField, Range(0f, 1f)] private float dirtRatio = 0.15f;
        [SerializeField] private float grassWeight = 65f;
        [SerializeField] private float weedWeight = 23f;
        [SerializeField] private float flowerWeight = 12f;

        [Header("노이즈(칸 단위)")]
        [Tooltip("군집 지름 - 같은 분류 덩어리 하나가 걸치는 칸 수")]
        [SerializeField] private float clusterTiles = 6f;
        [Tooltip("작은 노이즈 크기 - 경계를 들쭉날쭉하게 한다")]
        [SerializeField] private float detailTiles = 2f;
        [SerializeField, Range(0f, 1f)] private float detailStrength = 0.3f;

        [Header("셰이더(Docs/설계/121번 §5.6)")]
        [Tooltip("육각 무작위 샘플링 격자 크기(칸) - 잔디·잡초·꽃")]
        [SerializeField] private float hexScale = 0.6f;
        [Tooltip("육각 섞임 날카로움 - 높을수록 섞이는 구간이 좁고 대비가 유지된다")]
        [SerializeField] private float hexSharpness = 6f;
        [SerializeField] private float dirtEdgeNoise = 0.6f;
        [Tooltip("흙 경계 폭(칸) - 기본 3/256 = 이전 흙 경계 그림과 같은 값")]
        [SerializeField] private float dirtEdgeWidth = 3f / 256f;
        [SerializeField, Range(0f, 1f)] private float dirtRimDarkness = 0.25f;
        [SerializeField] private float softEdgeNoise = 0.6f;
        [Tooltip("잡초·꽃 경계 폭(칸)")]
        [SerializeField] private float softEdgeWidth = 0.35f;

        public Material Material => material;

        public bool IsUsable => grass != null && grass.depth > 0 && material != null;

        public BattleFloorGenerationSettings Settings => new(Depth(grass), Depth(weed), Depth(flower), Depth(dirt),
            dirtRatio, grassWeight, weedWeight, flowerWeight, clusterTiles, detailTiles, detailStrength);

        /// <summary>텍스처·장 수·조정 값을 머티리얼(뷰의 복사본)에 넣는다. 매 전투 호출 - Play 중 인스펙터 조정이 다음 전투에 반영된다.</summary>
        public void ApplyTo(Material target)
        {
            if (grass != null) target.SetTexture(GrassArrId, grass);
            if (weed != null) target.SetTexture(WeedArrId, weed);
            if (flower != null) target.SetTexture(FlowerArrId, flower);
            if (dirt != null) target.SetTexture(DirtArrId, dirt);
            if (edgeNoise != null) target.SetTexture(EdgeNoiseId, edgeNoise);
            target.SetVector(CountsId, new Vector4(Depth(grass), Depth(weed), Depth(flower), Depth(dirt)));
            target.SetFloat(HexScaleId, Mathf.Max(0.05f, hexScale));
            target.SetFloat(HexSharpId, Mathf.Max(1f, hexSharpness));
            target.SetFloat(DirtAmpId, dirtEdgeNoise);
            target.SetFloat(DirtWidthId, Mathf.Max(1e-4f, dirtEdgeWidth));
            target.SetFloat(DirtRimId, dirtRimDarkness);
            target.SetFloat(SoftAmpId, softEdgeNoise);
            target.SetFloat(SoftWidthId, Mathf.Max(1e-4f, softEdgeWidth));
        }

        /// <summary>풀이 바닥과 같은 흙 경계를 쓰도록 경계 노이즈와 세기만 넣는다(Docs/설계/165번 §4).</summary>
        public void ApplyDirtEdgeTo(Material target)
        {
            if (edgeNoise != null) target.SetTexture(EdgeNoiseId, edgeNoise);
            target.SetFloat(DirtAmpId, dirtEdgeNoise);
        }

        private static int Depth(Texture2DArray array) => array != null ? array.depth : 0;
    }
}
