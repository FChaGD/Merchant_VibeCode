using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 바닥 위에 서 있는 풀(Docs/설계/165번). 가로줄마다 렌더러 하나를 두고 줄 높이로 앞뒤 순서를 준다 - 유닛이 풀 사이에 끼어 그려진다.
    /// 모든 줄이 메시·머티리얼 하나를 공유하고 줄 구분은 오브젝트 위치로만 한다 - 줄마다 재질 값을 따로 주면 SRP Batcher 묶음이 깨진다.
    /// 배치는 바닥 뷰(BattleBackgroundGridView)가 바닥을 깐 직후 넘겨준다 - 흙 위치가 바닥과 어긋나지 않게 같은 배치를 쓴다.
    /// </summary>
    public class BattleGrassView : MonoBehaviour
    {
        // 유닛 발과 순서 값이 같을 때 유닛이 앞에 오도록 카메라에서 아주 조금 멀리 둔다 - 순서가 같으면 앞뒤가 정해지지 않아 깜빡일 수 있다.
        private const float DepthBehindUnits = 0.01f;
        // 카메라 거리로 앞뒤를 정할 때(Docs/설계/172번 §6) - 발 높이 0.5cm만큼만 민다. 더 밀면 옆 줄의 앞뒤까지 바뀐다.
        private const float RowDepthBias = BattleSortingOrder.DepthStep * 0.5f;
        private static readonly int SplatId = Shader.PropertyToID("_Splat");
        private static readonly int EdgeNoiseId = Shader.PropertyToID("_EdgeNoise");
        private static readonly int OriginId = Shader.PropertyToID("_Origin");
        private static readonly int MapVertsId = Shader.PropertyToID("_MapVerts");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int FloorMinId = Shader.PropertyToID("_FloorMin");
        private static readonly int TrailMapId = Shader.PropertyToID("_TrailMap");
        private static readonly int WindTimeId = Shader.PropertyToID("_WindTime");

        [SerializeField] private BattleGrassSet grassSet;

        private readonly List<MeshRenderer> rows = new();
        private readonly List<GrassPusher> pushers = new();
        private IGrassPusherSource pusherSource;
        private IBattleGrassTrailMap trailMap;
        private Transform rowRoot;
        private Mesh mesh;
        private Material materialInstance;
        private int meshClumps;
        private bool warnedUnusable;
        private float windTime;
        private int trailTiles;

        /// <summary>풀을 누를 유닛·마차 목록의 제공자. 없으면 반응 없이 바람만 분다.</summary>
        public void SetPusherSource(IGrassPusherSource source) => pusherSource = source;

        /// <summary>풀 줄을 미리 만들어 숨겨 둔다. 이미 풀이 깔려 있거나 풀 세트가 비어 있으면 아무것도 하지 않는다(경고는 까는 시점에 낸다).</summary>
        public void Prewarm(int tilesPerAxis)
        {
            if (grassSet == null || !grassSet.IsUsable || (rowRoot != null && rowRoot.gameObject.activeSelf)) return;
            EnsureRoot();
            rowRoot.gameObject.SetActive(false);
            EnsureRows(BattleGrassGeometry.RowCount(tilesPerAxis, grassSet.RowsPerTile));
        }

        // 자국 지도의 방식을 고르는 곳은 여기뿐이다(Docs/설계/172번 §7). 방식 전환은 다음 전투 배치부터 적용된다.
        private void EnsureTrailMap()
        {
            var usesGpu = BattleOptimization.GpuTrail && GpuBattleGrassTrailMap.IsSupported(grassSet.TrailShader);
            if (trailMap != null && trailMap is GpuBattleGrassTrailMap == usesGpu) return;
            trailMap?.Dispose();
            trailMap = usesGpu ? new GpuBattleGrassTrailMap(grassSet.TrailShader) : new CpuBattleGrassTrailMap();
        }

        private void EnsureRows(int count)
        {
            while (rows.Count < count) rows.Add(CreateRow(rows.Count));
        }

        /// <param name="layout">이번 전투의 바닥 배치. null이면 흙·얼룩 없는 풀밭(배치 맵 연결 누락).</param>
        public void Configure(BattleFloorLayout layout, int tilesPerAxis)
        {
            if (grassSet == null || !grassSet.IsUsable)
            {
                Hide();
                if (!warnedUnusable) Debug.LogWarning($"{nameof(BattleGrassView)}: 풀 세트가 비어 있어 풀 없이 진행한다(Field/배틀 테스트 인스톨러 재실행 확인).", this);
                warnedUnusable = true;
                return;
            }

            EnsureRoot();
            var half = tilesPerAxis * BattleFloorGeometry.TileSize * 0.5f;
            ApplyMaterial(layout, half);
            // 같은 바닥을 다시 깔 때도 비운다 - 배치가 새로 시작된다.
            var origin = transform.position;
            EnsureTrailMap();
            trailMap.Reset(new Vector2(origin.x - half, origin.y - half), half * 2f, grassSet.PushReach, grassSet.RecoverSeconds);
            trailTiles = tilesPerAxis;
            ApplyTrail(materialInstance);
            RebuildMesh(BattleGrassGeometry.ClumpsPerRow(tilesPerAxis, grassSet.ClumpsPerTile), half * 2f);

            var rowCount = BattleGrassGeometry.RowCount(tilesPerAxis, grassSet.RowsPerTile);
            EnsureRows(rowCount);
            var byDepth = BattleOptimization.DepthSorting;
            for (var i = 0; i < rows.Count; i++)
            {
                var used = i < rowCount;
                rows[i].gameObject.SetActive(used);
                if (!used) continue;
                var y = BattleGrassGeometry.RowRootY(i, tilesPerAxis, grassSet.RowsPerTile);
                var (order, z) = BattleSortingOrder.At(y, byDepth);
                rows[i].transform.localPosition = new Vector3(-half, y, 0f);
                var world = rows[i].transform.position;
                rows[i].transform.position = new Vector3(world.x, world.y, z + (byDepth ? RowDepthBias : DepthBehindUnits));
                // 줄 가운데 기준 - 앞뒤 오차가 세로 흩뜨림만큼 생긴다. 줄 간격을 넓히면 발보다 뒤에 있는 풀이 허리까지 덮는다.
                rows[i].sortingOrder = order;
            }
            rowRoot.gameObject.SetActive(true);
        }

        /// <summary>바닥 머티리얼에도 같은 자국을 넣는다. 풀을 깐 뒤에 부른다 - 배치 때 자국 그림이 새로 만들어질 수 있다. 풀이 없으면 빈 자국.</summary>
        public void ApplyTrailTo(Material floorMaterial)
        {
            if (rowRoot != null && rowRoot.gameObject.activeSelf) ApplyTrail(floorMaterial);
            else floorMaterial.SetTexture(TrailMapId, Texture2D.blackTexture);
        }

        private void ApplyTrail(Material target)
        {
            target.SetTexture(TrailMapId, trailMap.Texture);
            grassSet.ApplyTrailTo(target, trailTiles);
        }

        /// <summary>깐 풀과 바닥에 구름 그늘을 연결한다. 풀을 깐 뒤에 부른다 - 풀 세트가 비어 있으면 구름도 끈다.</summary>
        internal void ConfigureClouds(BattleCloudShadow clouds, BattleFloorLayout layout, Vector2 fieldMin, Material floorMaterial)
        {
            var hasGrass = rowRoot != null && rowRoot.gameObject.activeSelf;
            clouds.Configure(hasGrass ? grassSet.Clouds : null, layout, hasGrass ? grassSet.WindDirection(layout) : Vector2.zero, fieldMin, floorMaterial, hasGrass ? materialInstance : null);
        }

        public void Hide()
        {
            if (rowRoot != null) rowRoot.gameObject.SetActive(false);
        }

        // 셰이더 내장 시간은 디버그 배속을 따라가고 배속 60에서 풀이 떨린다 - 메뉴 정지만 따르는 시간을 직접 센다(Docs/설계/168번 §3).
        private void Update()
        {
            if (rowRoot == null || !rowRoot.gameObject.activeSelf) return;
            windTime += GameTime.UnscaledDelta;
            materialInstance.SetFloat(WindTimeId, windTime);
        }

        // 유닛 뷰가 이번 프레임 위치를 정한 뒤에 읽어야 풀이 한 프레임 늦지 않는다.
        private void LateUpdate()
        {
            if (rowRoot == null || !rowRoot.gameObject.activeSelf || pusherSource == null || grassSet.PushStrength <= 0f) return;
            pushers.Clear();
            pusherSource.CollectPushers(pushers);
            trailMap.Advance(pushers, GameTime.UnscaledDelta);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (materialInstance != null) Destroy(materialInstance);
            trailMap?.Dispose();
        }

        private void EnsureRoot()
        {
            if (rowRoot != null) return;
            rowRoot = new GameObject("GrassRows").transform;
            rowRoot.SetParent(transform, false);
            mesh = new Mesh { name = "BattleGrassRow", hideFlags = HideFlags.DontSave };
            materialInstance = new Material(grassSet.Material) { name = grassSet.Material.name + " (Instance)" };
        }

        // 배치가 없으면 이전 전투의 흙 정보가 남지 않게 빈 스플랫으로 되돌린다.
        private void ApplyMaterial(BattleFloorLayout layout, float half)
        {
            grassSet.ApplyTo(materialInstance);
            grassSet.ApplyWindTo(materialInstance, layout);
            var origin = transform.position;
            materialInstance.SetVector(FloorMinId, new Vector4(origin.x - half, origin.y - half, 0f, 0f));
            materialInstance.SetTexture(SplatId, layout != null ? layout.Splat : Texture2D.blackTexture);
            materialInstance.SetVector(OriginId, layout != null ? new Vector4(layout.OriginX, layout.OriginY, 0f, 0f) : Vector4.zero);
            materialInstance.SetFloat(MapVertsId, layout != null ? layout.Map.VertexCount : 1f);
            materialInstance.SetFloat(SeedId, layout != null ? layout.Map.Seed & 0xFFFF : 0f);
            if (layout != null)
            {
                layout.FloorSet.ApplySharedTo(materialInstance);
            }
            else
            {
                materialInstance.SetTexture(EdgeNoiseId, Texture2D.grayTexture);
                BattleFloorSet.DisableTonesOn(materialInstance);
            }
        }

        private MeshRenderer CreateRow(int index)
        {
            var battleLayer = LayerMask.NameToLayer(BattleFieldGeometry.BattleLayerName);
            var go = new GameObject("Row" + index, typeof(MeshFilter), typeof(MeshRenderer)) { layer = battleLayer < 0 ? 0 : battleLayer };
            go.transform.SetParent(rowRoot, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var row = go.GetComponent<MeshRenderer>();
            row.sharedMaterial = materialInstance;
            row.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            row.receiveShadows = false;
            row.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            row.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return row;
        }

        // 한 줄 = 포기 수만큼의 사각형. 꼭짓점에는 모서리(0/1)와 포기 번호만 담고 실제 위치는 셰이더가 정한다.
        // 그래서 화면 밖 판정용 경계는 메시에서 계산할 수 없어 직접 넣는다.
        private void RebuildMesh(int clumpCount, float width)
        {
            if (meshClumps != clumpCount)
            {
                var vertices = new Vector3[clumpCount * 4];
                var triangles = new int[clumpCount * 6];
                for (var i = 0; i < clumpCount; i++)
                {
                    var v = i * 4;
                    vertices[v] = new Vector3(0f, 0f, i);
                    vertices[v + 1] = new Vector3(1f, 0f, i);
                    vertices[v + 2] = new Vector3(0f, 1f, i);
                    vertices[v + 3] = new Vector3(1f, 1f, i);
                    var t = i * 6;
                    triangles[t] = v;
                    triangles[t + 1] = v + 2;
                    triangles[t + 2] = v + 1;
                    triangles[t + 3] = v + 2;
                    triangles[t + 4] = v + 3;
                    triangles[t + 5] = v + 1;
                }
                mesh.Clear();
                mesh.indexFormat = vertices.Length > ushort.MaxValue ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.vertices = vertices;
                mesh.triangles = triangles;
                meshClumps = clumpCount;
            }

            var overhang = grassSet.HorizontalOverhang;
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(-overhang, -grassSet.VerticalJitter, -0.1f), new Vector3(width + overhang, grassSet.VerticalJitter + grassSet.MaxScreenHeight, 0.1f));
            mesh.bounds = bounds;
        }
    }
}
