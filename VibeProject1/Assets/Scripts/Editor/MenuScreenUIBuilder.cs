using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>메뉴 화면(설계 143 §4)을 메뉴 버튼 캔버스 위에 get-or-create로 조립하고 UIManager의 MenuPanel에 연결한다. 캔버스가 ConstantPixelSize라 크기는 픽셀 고정이다.</summary>
    internal static class MenuScreenUIBuilder
    {
        private static readonly Color Background = new(0.10f, 0.08f, 0.06f, 1f);
        private static readonly Vector2 TabSize = new(140f, 48f);
        private static readonly Vector2 ItemSize = new(280f, 56f);
        private const float Margin = 40f;
        private const float TabGap = 12f;
        private const float ItemStep = 76f;
        private const float DisabledAlpha = 0.45f;

        public static void Build(MenuButtonView menuButton, UIManager uiManager)
        {
            var root = EditorUIBuilder.GetOrCreateUIObject(menuButton.transform.parent, "MenuScreen");
            EditorUIBuilder.SetStretch(root.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureImage(root, Background).raycastTarget = true; // 뒤 화면 클릭 차단
            EditorUIBuilder.EnsureMarker(root, MenuUIElementIds.Screen);

            var systemPage = Page(root.transform, "SystemPage");
            Item(systemPage, "Load", "불러오기", 0, enabled: false);
            Item(systemPage, "Save", "저장하기", 1, enabled: false);
            Item(systemPage, "Options", "옵션", 2, enabled: false);
            var quit = Item(systemPage, "Quit", "게임 종료", 3, enabled: true);

            var infoPage = Page(root.transform, "InfoPage");
            EditorUIBuilder.EnsureTextBlock(infoPage, "Placeholder", new Vector2(0.2f, 0.4f), new Vector2(0.8f, 0.6f), 26f, TextAlignmentOptions.Center, Color.white).text = "값 없음";

            var systemTab = Tab(root.transform, "SystemTab", "시스템", 0);
            var infoTab = Tab(root.transform, "InfoTab", "정보", 1);
            var close = PixelButton(root.transform, "Close", "X", Vector2.one, new Vector2(-Margin, -Margin), new Vector2(TabSize.y, TabSize.y));
            var confirm = EditorUIBuilder.BuildConfirmDialog(root.transform, "QuitConfirm", MenuUIElementIds.QuitConfirm);
            UIArtSkin.ApplyButtonFramesUnder(confirm.transform);

            var panel = EditorUIBuilder.GetOrAddComponent<MenuPanel>(uiManager.gameObject);
            var so = new SerializedObject(panel);
            so.FindProperty("root").objectReferenceValue = root;
            var tabs = so.FindProperty("tabs");
            tabs.arraySize = 2;
            SetTab(tabs.GetArrayElementAtIndex(0), MenuTab.System, systemTab, systemPage);
            SetTab(tabs.GetArrayElementAtIndex(1), MenuTab.Info, infoTab, infoPage);
            so.FindProperty("closeButton").objectReferenceValue = close;
            so.FindProperty("quitButton").objectReferenceValue = quit;
            so.FindProperty("quitConfirm").objectReferenceValue = confirm;
            so.FindProperty("menuButton").objectReferenceValue = menuButton;
            so.FindProperty("highlight").objectReferenceValue = menuButton.GetComponent<MenuButtonHighlightView>();
            so.ApplyModifiedProperties();

            root.transform.SetAsLastSibling();
            root.SetActive(false);
        }

        private static Transform Page(Transform parent, string name)
        {
            var page = EditorUIBuilder.GetOrCreateUIObject(parent, name);
            EditorUIBuilder.SetStretch(page.GetComponent<RectTransform>());
            return page.transform;
        }

        private static Button Item(Transform page, string name, string text, int index, bool enabled)
        {
            var button = PixelButton(page, name, text, new Vector2(0.5f, 0.5f), new Vector2(0f, (1.5f - index) * ItemStep), ItemSize);
            button.interactable = enabled;
            EditorUIBuilder.GetOrAddComponent<CanvasGroup>(button.gameObject).alpha = enabled ? 1f : DisabledAlpha;
            return button;
        }

        private static Button Tab(Transform parent, string name, string text, int index)
        {
            var button = PixelButton(parent, name, text, new Vector2(0f, 1f), new Vector2(Margin + index * (TabSize.x + TabGap), -Margin), TabSize);
            EditorUIBuilder.GetOrAddComponent<CanvasGroup>(button.gameObject);
            return button;
        }

        private static Button PixelButton(Transform parent, string name, string text, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(parent, name);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = EditorUIBuilder.EnsureImage(go, Color.white);
            var button = EditorUIBuilder.EnsureButton(go);
            EditorUIBuilder.EnsureLabel(go.transform, text, autoSize: true, minFontSize: 14f, maxFontSize: 26f);
            UIArtSkin.ApplyButtonFrame(image, singleLine: true);
            return button;
        }

        private static void SetTab(SerializedProperty element, MenuTab tab, Button button, Transform page)
        {
            element.FindPropertyRelative("Tab").enumValueIndex = (int)tab;
            element.FindPropertyRelative("Button").objectReferenceValue = button;
            element.FindPropertyRelative("ButtonGroup").objectReferenceValue = button.GetComponent<CanvasGroup>();
            element.FindPropertyRelative("Page").objectReferenceValue = page.gameObject;
        }
    }
}
