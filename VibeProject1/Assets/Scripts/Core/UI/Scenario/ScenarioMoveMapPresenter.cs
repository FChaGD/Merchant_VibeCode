using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// '이동' 창 지도(설계 138 §4.2) - 두 지점과 그 사이 도로 하나만 그린다. 다른 도시·관문·확대·이동은 없다. 실제 지도 좌표를 쓰지 않고
    /// 출발지(왼쪽)·도착지(오른쪽)를 가운데 높이에 나란히 두어 두 표식과 길만 크게 보인다(사용자 결정 2026-12-04). 표식·도로는 상행 준비 지도와 같은 프리팹을 쓰고, 표식·선은 한 번 만들어 재사용한다.
    /// </summary>
    public sealed class ScenarioMoveMapPresenter
    {
        // 배치 기준 크기 - 지도 영역에 맞춰 통째로 확대·축소한다(표식 좌표는 콘텐츠 가운데 기준).
        private static readonly Vector2 FrameSize = new(720f, 400f);
        private static readonly Vector2 OriginPosition = new(-190f, 0f);
        private static readonly Vector2 DestinationPosition = new(190f, 0f);

        private readonly RectTransform area;
        private readonly RectTransform content;
        private readonly TripMapMarkerView markerPrefab;
        private readonly TripRoadLineView linePrefab;
        private readonly IWorldMapReader map;

        private TripMapMarkerView origin;
        private TripMapMarkerView destination;
        private TripRoadLineView road;

        public ScenarioMoveMapPresenter(RectTransform area, RectTransform content, TripMapMarkerView markerPrefab, TripRoadLineView linePrefab, IWorldMapReader map)
        {
            this.area = area;
            this.content = content;
            this.markerPrefab = markerPrefab;
            this.linePrefab = linePrefab;
            this.map = map;
        }

        /// <summary>clicked(isDestination) - 출발지·도착지 클릭을 창이 판단한다.</summary>
        public void Show(ScenarioMoveRow row, Sprite originIcon, Sprite destinationIcon, Action<bool> clicked)
        {
            if (!map.TryGetCity(row.FromCityId, out var from) || !map.TryGetCity(row.ToCityId, out var to)) return;

            content.sizeDelta = FrameSize;
            var areaSize = area.rect.size;
            var scale = Mathf.Min(areaSize.x / FrameSize.x, areaSize.y / FrameSize.y);
            content.localScale = new Vector3(scale, scale, 1f);

            road ??= UnityEngine.Object.Instantiate(linePrefab, content);
            origin ??= UnityEngine.Object.Instantiate(markerPrefab, content);
            destination ??= UnityEngine.Object.Instantiate(markerPrefab, content);
            road.transform.SetAsFirstSibling(); // 선은 표식 뒤
            road.SetRaycastTarget(false);

            Place(origin, MapNodeId.City(from.Id), OriginPosition, originIcon, () => clicked(false));
            Place(destination, MapNodeId.City(to.Id), DestinationPosition, destinationIcon, () => clicked(true));
            road.SetEndpoints(OriginPosition, DestinationPosition);
            origin.SetRoleVisual(TripRole.Origin);
            destination.SetRoleVisual(null);
        }

        public void MarkDestinationSelected() => destination?.SetRoleVisual(TripRole.Destination);

        private static void Place(TripMapMarkerView marker, MapNodeId node, Vector2 position, Sprite icon, Action clicked)
        {
            marker.Bind(node);
            marker.SetAnchoredPosition(position);
            marker.SetIcon(icon);
            marker.SetHandlers(_ => clicked(), null, null, null);
        }
    }
}
