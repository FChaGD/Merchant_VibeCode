using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// Bootstrap 상주 메뉴 버튼(설계 142)을 get-or-create로 조립한다. 정렬 순서는 콘텐츠 씬 캔버스(0)보다 위, 씬 전환 커튼(100)보다 아래 - 전환 중에는 커튼이 덮는다.
    /// 자리는 1280x720에서 모달·시설 화면과 겹치지 않는 우측 끝이고, 재화 HUD(HudUIBuilder)가 그 왼쪽으로 비켜 있다.
    /// </summary>
    internal static class MenuButtonUIBuilder
    {
        private const string CirclePath = "Assets/Sprites/Formation/Circle.png";
        private const int SortingOrder = 50;
        private const float Size = 44f;
        private const float MarginRight = 4f;
        private const float MarginTop = 46f;

        private static readonly Color ButtonColor = new(0.12f, 0.09f, 0.06f, 0.85f);
        private static readonly Color BarColor = new(0.95f, 0.87f, 0.7f, 1f);

        public static MenuButtonView Build(Transform managersRoot)
        {
            var canvas = EditorUIBuilder.GetOrCreateManager<Canvas>(managersRoot, "MenuButtonCanvas");
            canvas.gameObject.layer = LayerMask.NameToLayer("UI");
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            // Hub/Field 캔버스와 같은 1 unit = 1 픽셀 - 재화 HUD와의 간격이 해상도마다 같다.
            var scaler = EditorUIBuilder.GetOrAddComponent<CanvasScaler>(canvas.gameObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            EditorUIBuilder.GetOrAddComponent<GraphicRaycaster>(canvas.gameObject);

            var go = EditorUIBuilder.GetOrCreateUIObject(canvas.transform, "MenuButton");
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-MarginRight, -MarginTop);
            rect.sizeDelta = new Vector2(Size, Size);
            var image = EditorUIBuilder.EnsureImage(go, ButtonColor);
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CirclePath);
            if (image.sprite == null) Debug.LogWarning($"{nameof(MenuButtonUIBuilder)}: '{CirclePath}'가 없어 메뉴 버튼이 사각형으로 보인다.");
            var button = EditorUIBuilder.GetOrAddComponent<Button>(go);
            button.targetGraphic = image;
            EditorUIBuilder.EnsureMarker(go, MenuUIElementIds.MenuButton);

            // 메뉴 기호 아이콘이 생기기 전까지 쓰는 막대 3개(Placeholder).
            BuildBars(go.transform, BarColor);
            BuildHighlight(go, AssetDatabase.LoadAssetAtPath<Sprite>(EditorUIBuilder.WhiteCirclePath));

            var view = EditorUIBuilder.GetOrAddComponent<MenuButtonView>(go);
            var so = new SerializedObject(view);
            so.FindProperty("button").objectReferenceValue = button;
            so.FindProperty("group").objectReferenceValue = EditorUIBuilder.GetOrAddComponent<CanvasGroup>(go);
            so.ApplyModifiedProperties();
            return view;
        }

        private static void BuildBars(Transform parent, Color color)
        {
            for (var i = 0; i < 3; i++)
            {
                var bar = EditorUIBuilder.GetOrCreateUIObject(parent, $"Bar{i}");
                var centerY = 0.66f - i * 0.16f;
                EditorUIBuilder.SetAnchors(bar.GetComponent<RectTransform>(), new Vector2(0.3f, centerY - 0.035f), new Vector2(0.7f, centerY + 0.035f));
                EditorUIBuilder.EnsureImage(bar, color).raycastTarget = false;
            }
        }

        // 강조용으로 겹쳐 두는 버튼 그림(설계 143 §6). 어두운 배경에서도 보이게 버튼과 색을 뒤집는다.
        private static void BuildHighlight(GameObject button, Sprite circle)
        {
            var ghost = EditorUIBuilder.GetOrCreateUIObject(button.transform, "Highlight");
            EditorUIBuilder.SetStretch(ghost.GetComponent<RectTransform>());
            var image = EditorUIBuilder.EnsureImage(ghost, PulseUIBuilder.GhostColor);
            image.sprite = circle;
            image.raycastTarget = false;
            BuildBars(ghost.transform, ButtonColor);
            var group = EditorUIBuilder.GetOrAddComponent<CanvasGroup>(ghost);
            group.blocksRaycasts = false;
            group.interactable = false;
            ghost.SetActive(false);

            var highlight = EditorUIBuilder.GetOrAddComponent<MenuButtonHighlightView>(button);
            var so = new SerializedObject(highlight);
            so.FindProperty("ghost").objectReferenceValue = ghost.GetComponent<RectTransform>();
            so.FindProperty("ghostGroup").objectReferenceValue = group;
            so.ApplyModifiedProperties();
        }
    }
}
