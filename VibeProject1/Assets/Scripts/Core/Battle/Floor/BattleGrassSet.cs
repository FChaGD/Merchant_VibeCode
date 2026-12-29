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

        [SerializeField] private Texture2DArray clumps;
        [SerializeField] private Material material;

        [Header("간격(2m 칸 하나 기준)")]
        [Tooltip("가로줄 수 - 많을수록 유닛과의 앞뒤가 정확해지고 그리기 횟수가 늘어난다")]
        [SerializeField, Range(1, 16)] private int rowsPerTile = 16;
        [Tooltip("한 줄의 포기 수")]
        [SerializeField, Range(1, 32)] private int clumpsPerTile = 5;

        [Header("포기(m)")]
        [SerializeField] private float minHeight = 0.12f;
        [SerializeField] private float maxHeight = 0.20f;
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
        [SerializeField] private float pointMinHeight = 0.22f;
        [SerializeField] private float pointMaxHeight = 0.30f;
        [Tooltip("그림 배열 끝에서 꽃 앞에 놓인 넓은 잎·키 큰 풀 장 수")]
        [SerializeField, Min(0)] private int leafCount = 2;
        [Tooltip("그림 배열 맨 끝의 꽃 장 수")]
        [SerializeField, Min(0)] private int flowerCount = 5;

        public Material Material => material;
        public int RowsPerTile => Mathf.Max(1, rowsPerTile);
        public int ClumpsPerTile => Mathf.Max(1, clumpsPerTile);
        /// <summary>포인트 풀까지 포함한 최대 높이 - 화면 밖 판정이 일반 풀 높이만 보면 화면 아래 끝에서 꽃이 갑자기 사라진다.</summary>
        public float MaxHeight => Mathf.Max(CommonMaxHeight, HasPoints ? PointMaxHeight : 0f);
        public float VerticalJitter => verticalJitter;
        /// <summary>줄 양 끝에서 포기 그림이 바닥 밖으로 나갈 수 있는 폭 - 화면 밖 판정이 끝 포기를 자르지 않게.</summary>
        public float HorizontalOverhang => horizontalJitter + MaxHeight * Aspect * 0.5f;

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
    }
}
