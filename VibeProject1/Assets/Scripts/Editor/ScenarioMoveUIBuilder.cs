using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// '이동' 창 조립(설계 138 §4.1). 상행 준비 창과 같은 자리 배치(지도 왼쪽, 정보 패널 오른쪽, 출발 버튼 아래)를 쓰되 닫기·배치·지역 선택·요약·확대가 없다.
    /// 지도 콘텐츠는 스크롤 없이 지역 전체를 영역에 맞춰 축소한다(배율은 런타임 표시기가 정한다).
    /// </summary>
    internal static class ScenarioMoveUIBuilder
    {
        public static void Build(Transform modalPopups)
        {
            TripMapPrefabs.GetOrCreateCityMarker();
            TripMapPrefabs.GetOrCreateRoadLine();

            var panelRoot = EditorUIBuilder.GetOrCreateUIObject(modalPopups, "ScenarioMovePanel");
            EditorUIBuilder.SetStretch(panelRoot.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureImage(panelRoot, new Color(0.12f, 0.1f, 0.08f, 0.85f));
            EditorUIBuilder.EnsureMarker(panelRoot, ScenarioMoveUIElementIds.PanelRoot);

            var area = EditorUIBuilder.GetOrCreateUIObject(panelRoot.transform, "Map");
            EditorUIBuilder.SetAnchors(area.GetComponent<RectTransform>(), new Vector2(0.06f, 0.16f), new Vector2(0.62f, 0.92f));
            EditorUIBuilder.EnsureImage(area, new Color(0.55f, 0.75f, 0.55f, 1f));
            EditorUIBuilder.GetOrAddComponent<RectMask2D>(area);
            EditorUIBuilder.EnsureMarker(area, ScenarioMoveUIElementIds.MapArea);

            var content = EditorUIBuilder.GetOrCreateUIObject(area.transform, "Content");
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = contentRect.anchorMax = contentRect.pivot = new Vector2(0.5f, 0.5f);
            contentRect.sizeDelta = new Vector2(TripMapView.ContentSize, TripMapView.ContentSize);
            contentRect.anchoredPosition = Vector2.zero;
            EditorUIBuilder.EnsureMarker(content, ScenarioMoveUIElementIds.MapContent);

            TripLocationInfoUIBuilder.Build(panelRoot.transform, "OriginInfo", ScenarioMoveUIElementIds.OriginInfoRoot, new Vector2(0.64f, 0.58f), new Vector2(0.94f, 0.92f));
            TripLocationInfoUIBuilder.Build(panelRoot.transform, "DestinationInfo", ScenarioMoveUIElementIds.DestinationInfoRoot, new Vector2(0.64f, 0.37f), new Vector2(0.94f, 0.57f));

            var start = EditorUIBuilder.GetOrCreateUIObject(panelRoot.transform, "StartButton");
            EditorUIBuilder.SetAnchors(start.GetComponent<RectTransform>(), new Vector2(0.30f, 0.03f), new Vector2(0.70f, 0.14f));
            EditorUIBuilder.EnsureImage(start, new Color(0.71f, 0.32f, 0.03f, 1f));
            EditorUIBuilder.EnsureButton(start);
            var label = EditorUIBuilder.EnsureLabel(start.transform, "출발");
            label.fontSize = 30;
            label.color = Color.white;
            label.fontStyle = FontStyles.Bold;
            EditorUIBuilder.EnsureMarker(start, ScenarioMoveUIElementIds.StartButton);

            panelRoot.SetActive(false);
        }
    }
}
