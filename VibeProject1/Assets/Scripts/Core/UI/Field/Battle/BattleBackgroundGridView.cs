using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 바닥을 사각형 메시 1장 + 스플랫 셰이더로 깐다(Docs/설계/121번 §3·§5). 클래스 이름은 이력(그리드 → Tilemap → 셰이더)이다 -
    /// Field·배틀 테스트 인스톨러와 연결 코드가 이 이름의 직렬화 참조를 들고 있어 바꾸지 않는다.
    /// 칸마다 그림을 바꿔 끼우면 칸 경계가 직선으로 드러나서(설계 120 인게임 A4) 칸 단위 렌더링을 쓰지 않는다. 드로우 1회.
    /// 배치 영역은 기존과 같이 적 스폰 링을 전부 감싸는 원점 중심 정사각형이다 - 그보다 좁으면 카메라가 스폰 지점 쪽으로 팬할 때 빈 배경이 드러난다.
    /// 배치 맵이 없으면(인스톨러 미재실행) 단일 그림 모드로 전체를 채운다 - 바닥이 비거나 전투가 막히면 안 된다.
    /// 메시 오브젝트는 실행 중에 만든다 - 씬 구조를 바꾸지 않아 인스톨러 재실행 없이도 동작한다.
    /// </summary>
    public class BattleBackgroundGridView : MonoBehaviour, IGroundShade
    {
        // 유닛(Y기반 정렬, 대략 수백~수천 범위)보다 항상 아래 - sortingOrder는 short 범위만 유효하다
        // (−100000을 넣었다가 부호가 뒤집혀 유닛 앞에 그려진 사례, 2026-08-29).
        private const int FloorSortingOrder = -30000;
        private const string SingleKeyword = "_FLOOR_SINGLE";
        // 그림이 하나도 없을 때의 예전 녹색 틴트(Placeholder).
        private static readonly Color DefaultTileColor = new(0.32f, 0.4f, 0.28f, 1f);
        private static readonly int SplatId = Shader.PropertyToID("_Splat");
        private static readonly int OriginId = Shader.PropertyToID("_Origin");
        private static readonly int MapVertsId = Shader.PropertyToID("_MapVerts");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int MainTexRectId = Shader.PropertyToID("_MainTex_Rect");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // 배치 맵이 없을 때 전체에 까는 단일 그림 - 잔디 첫 장을 인스톨러가 연결한다.
        // 필드 이름은 예전 단일 바닥 그림 시절 그대로 둔다 - 이미 저장된 씬의 직렬화 참조를 잃지 않게.
        [SerializeField] private Sprite tileSprite;
        // 배치 맵을 받지 못한 씬도 셰이더를 얻도록 인스톨러가 직접 연결한다. 배치가 있으면 바닥 세트의 머티리얼이 우선.
        [SerializeField] private Material floorMaterial;

        private IBattleFloorLayoutSource layoutSource;
        private IGrassPusherSource pusherSource;
        private MeshRenderer meshRenderer;
        private BattleGrassView grassView;
        private readonly BattleCloudShadow clouds = new();
        private Mesh mesh;
        private Material materialInstance;
        private Material instanceSource;
        private int meshTilesPerAxis;
        private bool warnedNoMaterial;

        /// <summary>Field 진입 때 배치 맵 창구를 연결한다(없으면 단일 그림).</summary>
        public void SetLayoutSource(IBattleFloorLayoutSource source) => layoutSource = source;

        /// <summary>풀을 누를 유닛·마차 목록의 제공자를 연결한다 - 전투 표시가 뷰를 다시 연결할 때 넘긴다.</summary>
        public void SetGrassPusherSource(IGrassPusherSource source) => pusherSource = source;

        private void Awake()
        {
            grassView = GetComponent<BattleGrassView>();
            EnsureMeshObject();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (materialInstance != null) Destroy(materialInstance);
        }

        // 유닛 뷰(실행 순서 100)가 그늘을 읽기 전에 구름을 옮긴다. 시간 규칙은 바람과 같다(메뉴에서만 멈춤).
        private void Update() => clouds.Advance(GameTime.UnscaledDelta);

        public float ShadeAt(Vector2 worldPosition) => clouds.ShadeAt(worldPosition);

        /// <summary>필드 로딩 때 시간이 걸리는 것(풀 줄)을 최대 전장 크기로 만들어 숨겨 둔다(Docs/설계/170번 §5). 바닥 배치는 꺼내지 않는다 - 상행용 배치 순서가 소모된다.</summary>
        public void Prewarm()
        {
            // 필드 이동 중에는 전투 루트가 꺼져 있어 Awake가 아직 돌지 않았을 수 있다.
            if (grassView == null) grassView = GetComponent<BattleGrassView>();
            EnsureMeshObject();
            if (grassView != null) grassView.Prewarm(BattleFloorGeometry.MaxTilesPerAxis);
        }

        /// <summary>
        /// 전투 시작마다 전투 표시(BattleViewPresenter)가, 배틀 테스트는 세팅 단계에 호출한다 - 스폰 링 전체를 감싸는 정사각형 바닥을 다시 깐다.
        /// </summary>
        public void ConfigureField(float spawnRadius)
        {
            EnsureMeshObject();
            var tilesPerAxis = BattleFloorGeometry.TilesPerAxis(spawnRadius);

            BattleFloorLayout layout = null;
            if (layoutSource != null && layoutSource.TryTakeLayout(tilesPerAxis, out var taken)) layout = taken;
            // 맵이 필요 칸 수보다 작으면(현 공식상 없음) 받은 크기만큼만 깐다.
            if (layout != null) tilesPerAxis = layout.Size;

            var material = PrepareMaterial(layout != null ? layout.FloorSet.Material : null);
            if (material == null)
            {
                meshRenderer.enabled = false;
                if (grassView != null) grassView.Hide();
                if (!warnedNoMaterial) Debug.LogWarning($"{nameof(BattleBackgroundGridView)}: 바닥 머티리얼이 없어 바닥 없이 진행한다(Field/배틀 테스트 인스톨러 재실행 확인).", this);
                warnedNoMaterial = true;
                return;
            }

            if (layout != null) ApplyLayout(material, layout);
            else ApplySingle(material);

            if (meshTilesPerAxis != tilesPerAxis) RebuildMesh(tilesPerAxis);
            meshRenderer.enabled = true;

            // 원점 중심 [−n, n]m(칸 2m) - 예전 칸별 배치와 같은 범위.
            var half = tilesPerAxis * BattleFloorGeometry.TileSize * 0.5f;
            meshRenderer.transform.localPosition = new Vector3(-half, -half, 0f);

            // 흙 위치가 바닥과 어긋나지 않게 같은 배치를 바로 넘긴다(Docs/설계/165번 §3). 풀 뷰가 없는 옛 씬은 바닥만 깐다.
            if (grassView == null) return;
            grassView.SetPusherSource(pusherSource);
            grassView.Configure(layout, tilesPerAxis);
            grassView.ApplyTrailTo(material);
            grassView.ConfigureClouds(clouds, layout, (Vector2)transform.position - new Vector2(half, half), material);
        }

        private static void ApplyLayout(Material material, BattleFloorLayout layout)
        {
            material.DisableKeyword(SingleKeyword);
            layout.FloorSet.ApplyTo(material);
            material.SetTexture(SplatId, layout.Splat);
            material.SetVector(OriginId, new Vector4(layout.OriginX, layout.OriginY, 0f, 0f));
            material.SetFloat(MapVertsId, layout.Map.VertexCount);
            // float 속성으로 넘기므로 정수가 정확히 표현되는 범위로 줄인다.
            material.SetFloat(SeedId, (layout.Map.Seed & 0xFFFF));
        }

        private void ApplySingle(Material material)
        {
            material.EnableKeyword(SingleKeyword);
            material.SetVector(OriginId, Vector4.zero);
            if (tileSprite != null && tileSprite.texture != null)
            {
                var texture = tileSprite.texture;
                var rect = tileSprite.textureRect;
                material.SetTexture(MainTexId, texture);
                material.SetVector(MainTexRectId, new Vector4(rect.x / texture.width, rect.y / texture.height, rect.width / texture.width, rect.height / texture.height));
                material.SetColor(BaseColorId, Color.white);
            }
            else
            {
                material.SetTexture(MainTexId, Texture2D.whiteTexture);
                material.SetVector(MainTexRectId, new Vector4(0f, 0f, 1f, 1f));
                material.SetColor(BaseColorId, DefaultTileColor);
            }
        }

        // 원본 머티리얼이 바뀔 때만 복사본을 새로 만든다 - 전투마다 Instantiate하지 않는다.
        private Material PrepareMaterial(Material preferred)
        {
            var source = preferred != null ? preferred : floorMaterial;
            if (source == null) return null;
            if (materialInstance != null && instanceSource == source) return materialInstance;
            if (materialInstance != null) Destroy(materialInstance);
            materialInstance = new Material(source) { name = source.name + " (Instance)" };
            instanceSource = source;
            meshRenderer.sharedMaterial = materialInstance;
            return materialInstance;
        }

        private void EnsureMeshObject()
        {
            if (meshRenderer != null) return;
            var battleLayer = LayerMask.NameToLayer(BattleFieldGeometry.BattleLayerName);
            if (battleLayer < 0) battleLayer = 0;

            var go = new GameObject("FloorMesh", typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = battleLayer;
            go.transform.SetParent(transform, false);
            mesh = new Mesh { name = "BattleFloorMesh", hideFlags = HideFlags.DontSave };
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = go.GetComponent<MeshRenderer>();
            meshRenderer.sortingOrder = FloorSortingOrder;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            meshRenderer.enabled = false;
        }

        // 한 변 n칸 사각형. UV = 칸 좌표(0 ~ n) - 셰이더가 잘라내기 시작 칸을 더해 맵 칸 좌표로 쓴다.
        private void RebuildMesh(int tilesPerAxis)
        {
            var side = tilesPerAxis * BattleFloorGeometry.TileSize;
            mesh.Clear();
            mesh.vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(side, 0f, 0f), new Vector3(0f, side, 0f), new Vector3(side, side, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(tilesPerAxis, 0f), new Vector2(0f, tilesPerAxis), new Vector2(tilesPerAxis, tilesPerAxis) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            meshTilesPerAxis = tilesPerAxis;
        }
    }
}
