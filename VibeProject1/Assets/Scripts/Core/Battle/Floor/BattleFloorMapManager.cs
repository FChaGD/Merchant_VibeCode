using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 바닥 배치 맵·스플랫 텍스처 보관·선택(기획 119 §4, Docs/설계/120번 §5·121번 §3). 맵 계산과 스플랫 업로드는 Field 로딩 작업으로 미리 끝내
    /// 전투 시작 때 멈춤이 없게 한다 - 바닥 뷰는 Field 씬 소속이라 씬마다 새로 생기므로 맵은 Bootstrap 상주인 이쪽이 갖는다.
    /// Field 진입마다 새로 만든다(이전 상행의 사용 기록 초기화). 스플랫 텍스처는 GPU 자원이라 재생성·파기 때 직접 Destroy해 재진입마다 쌓이지 않게 한다.
    /// 로딩 작업이 돌지 않은 채 전투가 열리면(디버그 진입 등) 첫 요청 때 기본 장 수로 만든다 - 바닥이 비는 것보다 한 번의 계산이 낫다.
    /// </summary>
    public class BattleFloorMapManager : MonoBehaviour, IManagedComponent, IBattleFloorLayoutSource
    {
        [SerializeField] private BattleFloorSet floorSet;

        private readonly List<BattleFloorMap> maps = new();
        private readonly List<Texture2D> splats = new();
        private readonly System.Random random = new();
        private BattleFloorMapPicker picker;
        private ITripItinerary itinerary;

        public void RegisterSelf(IDependencyRegistrar registrar) => registrar.Register<IBattleFloorLayoutSource>(this);

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            registrar.TryResolve(out itinerary);
            // 전환 시작 때 작업 수가 정해져 있어야 로딩바가 뒤로 가지 않는다(설계 67번 §4.3) - 초기화 때 한 번 등록한다.
            if (registrar.TryResolve<ISceneLoadingTaskRegistry>(out var loadingTasks))
            {
                loadingTasks.Register(ContentSceneId.Field, new ActionSceneLoadingTask("전투 바닥 준비 중", PrepareMaps));
            }
        }

        public bool TryTakeLayout(int tilesPerAxis, out BattleFloorLayout layout)
        {
            layout = null;
            if (floorSet == null || !floorSet.IsUsable)
            {
                Debug.LogWarning($"{nameof(BattleFloorMapManager)}: 바닥 세트가 없거나 텍스처·머티리얼이 비어 있어 단일 그림 바닥으로 깐다(Build Bootstrap Scene 재실행 확인).", this);
                return false;
            }

            if (maps.Count == 0) PrepareMaps();

            var index = picker.NextMapIndex();
            var map = maps[index];
            var size = tilesPerAxis;
            if (size > map.Size)
            {
                Debug.LogWarning($"{nameof(BattleFloorMapManager)}: 필요한 칸 수({tilesPerAxis})가 맵({map.Size})보다 커 맵 전체를 쓴다.", this);
                size = map.Size;
            }

            layout = new BattleFloorLayout(floorSet, map, splats[index], picker.NextCropOrigin(map.Size, size), picker.NextCropOrigin(map.Size, size), size);
            return true;
        }

        private void OnDestroy() => ReleaseSplats();

        private void PrepareMaps()
        {
            maps.Clear();
            ReleaseSplats();
            if (floorSet == null || !floorSet.IsUsable) return;

            var plan = itinerary?.CurrentPlan;
            var count = BattleFloorGeometry.MapCountFor(plan != null ? plan.TotalDurationSeconds : null);
            var size = BattleFloorGeometry.MaxTilesPerAxis;
            var settings = floorSet.Settings;
            for (var i = 0; i < count; i++)
            {
                var map = BattleFloorMapGenerator.Generate(size, settings, random);
                maps.Add(map);
                splats.Add(CreateSplat(map));
            }
            picker = new BattleFloorMapPicker(maps.Count, random);
        }

        // 선형(값 그대로)·쌍선형(꼭짓점 보간)·clamp(맵 밖 꼭짓점 없음). 업로드 후 CPU 사본은 버린다.
        private static Texture2D CreateSplat(BattleFloorMap map)
        {
            var n = map.VertexCount;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false, true)
            {
                name = "BattleFloorSplat",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(BattleFloorSplat.ToPixels(map));
            texture.Apply(false, true);
            return texture;
        }

        private void ReleaseSplats()
        {
            foreach (var texture in splats)
            {
                if (texture != null) Destroy(texture);
            }
            splats.Clear();
        }
    }
}
