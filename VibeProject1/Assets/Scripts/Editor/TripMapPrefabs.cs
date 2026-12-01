using Game.Core;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 상행 준비 지도의 마커·도로 선 프리팹을 get-or-create로 만든다(Docs/설계/69번 §7). Hub 인스톨러(지도 화면)와 Bootstrap
    /// 인스톨러(TripPanel 필드 배선)가 함께 쓰므로 어느 한 인스톨러 안에 두지 않는다(CLAUDE.md - 인스톨러끼리 내부 메서드 의존 금지).
    /// 예전엔 Hub 인스톨러가 프리팹만 만들고 TripPanel 연결은 수동이었다 - 이제 Bootstrap 인스톨러가 여기서 받아 바로 연결한다.
    /// 도시·관문은 같은 컴포넌트(TripMapMarkerView)를 쓰고 모양·라벨만 다르다. 파일 이름은 기존 프리팹을 그대로 이어 쓰려고 유지한다.
    /// 그림(설계 134 §5)은 프리팹이 이미 있어도 매번 다시 입힌다.
    /// </summary>
    internal static class TripMapPrefabs
    {
        private const string Folder = "Assets/Prefabs/UI/Trip";
        private const string CityMarkerPath = Folder + "/TripDebugCityMarker.prefab";
        private const string GateMarkerPath = Folder + "/TripGateMarker.prefab";
        private const string RoadLinePath = Folder + "/TripDebugRoadLine.prefab";

        // 표식 크기 - 처음엔 도시 48·관문 44였으나 그림 표식에서 너무 작아 4배로 키웠다(사용자 지시 2026-12-02).
        // 지도 최대 확대(2.5배)에서도 아이콘 그림(512px)이 늘어나 흐려지지 않는 크기다.
        private static readonly Vector2 CityMarkerSize = new(192f, 192f);
        private static readonly Vector2 GateMarkerSize = new(176f, 176f);

        // 도로 띠 굵기(설계 134 §5.2) - 예전 6px 단색 선에서는 흙길 무늬가 보이지 않아 키웠다.
        private const float RoadThickness = 20f;

        public static TripMapMarkerView GetOrCreateCityMarker()
        {
            EnsureFolder();
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(CityMarkerPath);
            if (existing != null) return UpdateMarkerArt(CityMarkerPath, UIArtAssets.CityMarkerIcon, CityMarkerSize);

            var go = CreateMarkerRoot("TripCityMarker", CityMarkerSize, FormationPlaceholderIcons.GetOrCreateCircle(), Color.white, out var image);
            var view = go.AddComponent<TripMapMarkerView>();
            var so = new SerializedObject(view);
            so.FindProperty("iconImage").objectReferenceValue = image;
            so.ApplyModifiedProperties();
            Save(go, CityMarkerPath);
            return UpdateMarkerArt(CityMarkerPath, UIArtAssets.CityMarkerIcon, CityMarkerSize);
        }

        // 관문은 도시와 다른 모양(사각형) + 가리키는 지역 이름 라벨(기획 68번 §4-8).
        public static TripMapMarkerView GetOrCreateGateMarker()
        {
            EnsureFolder();
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(GateMarkerPath);
            if (existing != null) return UpdateMarkerArt(GateMarkerPath, UIArtAssets.GateMarkerIcon, GateMarkerSize);

            var go = CreateMarkerRoot("TripGateMarker", GateMarkerSize, FormationPlaceholderIcons.GetOrCreateSquare(), Color.white, out var image);
            var labelGo = new GameObject("Label", typeof(RectTransform));
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.SetParent(go.transform, false);
            labelRect.anchorMin = new Vector2(0.5f, 0f);
            labelRect.anchorMax = new Vector2(0.5f, 0f);
            labelRect.pivot = new Vector2(0.5f, 1f);
            labelRect.sizeDelta = new Vector2(160f, 28f);
            labelRect.anchoredPosition = new Vector2(0f, -2f);
            var label = EditorUIBuilder.EnsureText(labelGo);
            label.fontSize = 18f;
            label.color = Color.black;
            label.alignment = TextAlignmentOptions.Top;
            label.raycastTarget = false;

            var view = go.AddComponent<TripMapMarkerView>();
            var so = new SerializedObject(view);
            so.FindProperty("iconImage").objectReferenceValue = image;
            so.FindProperty("label").objectReferenceValue = label;
            so.ApplyModifiedProperties();
            Save(go, GateMarkerPath);
            return UpdateMarkerArt(GateMarkerPath, UIArtAssets.GateMarkerIcon, GateMarkerSize);
        }

        public static TripRoadLineView GetOrCreateRoadLine()
        {
            EnsureFolder();
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(RoadLinePath);
            if (existing != null) return UpdateRoadArt();

            var go = new GameObject("TripRoadLine", typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(100f, 6f);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.3f, 0.3f, 0.3f, 0.9f);
            image.raycastTarget = true;

            var view = go.AddComponent<TripRoadLineView>();
            var so = new SerializedObject(view);
            so.FindProperty("lineImage").objectReferenceValue = image;
            so.ApplyModifiedProperties();

            PrefabUtility.SaveAsPrefabAsset(go, RoadLinePath);
            Object.DestroyImmediate(go);
            return UpdateRoadArt();
        }

        // 그림 반영(설계 134 §5.1) - 프리팹이 이미 있으면 위 생성 경로를 타지 않으므로, 생성·기존 두 경로 모두 여기서 그림·색·크기를 맞춘다.
        // 재실행해도 같은 값으로 덮어쓰므로 안전하다. 기존 프리팹을 고칠 때는 반드시 EditPrefab 안에서 고친다(같은 이유 - 아래 도로 연결 보정 참조).
        private static TripMapMarkerView UpdateMarkerArt(string path, string iconName, Vector2 size)
        {
            EditPrefab(path, root =>
            {
                UIArtSkin.ApplyIcon(root.GetComponent<Image>(), iconName);
                ((RectTransform)root.transform).sizeDelta = size;
            });
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<TripMapMarkerView>();
        }

        // 도로는 띠 그림을 가로로 반복한다. 반복 단위는 띠 높이가 선 굵기와 같아지도록 배율을 맞춘다.
        private static TripRoadLineView UpdateRoadArt()
        {
            EditPrefab(RoadLinePath, root =>
            {
                var image = root.GetComponent<Image>();
                // 예전에 만든 프리팹에는 lineImage 연결이 빠져 있을 수 있다 - 재실행 때 맞춘다. 연결 보정도 그림 반영과 같은 열기·저장 안에서 해야
                // 한다 - 메모리의 프리팹 에셋만 고치면 디스크에서 다시 여는 이 단계의 저장에 덮여 사라진다.
                var view = root.GetComponent<TripRoadLineView>();
                if (view != null)
                {
                    var so = new SerializedObject(view);
                    so.FindProperty("lineImage").objectReferenceValue = image;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                var sprite = UIArtAssets.LoadTexture(UIArtAssets.MapRoad);
                if (image == null || sprite == null) return;
                image.sprite = sprite;
                image.type = Image.Type.Tiled;
                image.color = Color.white;
                image.pixelsPerUnitMultiplier = UIArtSkin.TiledMultiplier(sprite, sprite.rect.height, RoadThickness);
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, RoadThickness);
            });
            return AssetDatabase.LoadAssetAtPath<GameObject>(RoadLinePath).GetComponent<TripRoadLineView>();
        }

        private static void EditPrefab(string path, System.Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static GameObject CreateMarkerRoot(string name, Vector2 size, Sprite sprite, Color color, out Image image)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = true;
            return go;
        }

        private static void Save(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/UI")) AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs/UI", "Trip");
        }
    }
}
