using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 미니 대사창(설계 176 §6)을 get-or-create로 조립한다. 재화 HUD와 같은 층이라 시설 화면 위에도 보인다.
    /// 자리는 인벤토리 단축 버튼 묶음 바로 아래다 - 묶음이 HUD 아래 픽셀 거리 + 화면 비율로 쌓이므로 같은 방식으로 계산해야 해상도가 바뀌어도 겹치지 않는다.
    /// </summary>
    internal static class MiniTalkUIBuilder
    {
        private const float Height = 112f;
        private const float FaceSize = 84f;
        private const float Padding = 14f;

        public static void Build(Transform popupExemptLayer, SceneUIRoot sceneUIRoot, DialoguePortraitCatalog portraits)
        {
            var root = EditorUIBuilder.GetOrCreateUIObject(popupExemptLayer, "MiniTalk");
            EditorUIBuilder.EnsureMarker(root, MiniTalkUIElementIds.Window);
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f - EditorHubLayout.InventoryShortcutsHeightRatio(sceneUIRoot));
            rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-EditorHubLayout.RightColumnMarginPx, -(EditorHubLayout.InventoryShortcutTopInsetPx + EditorHubLayout.RightColumnGapPx));
            rect.sizeDelta = new Vector2(EditorHubLayout.RightColumnWidthPx, Height);

            var body = EditorUIBuilder.GetOrCreateUIObject(root.transform, "Body");
            EditorUIBuilder.SetStretch(body.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureImage(body, new Color(0f, 0f, 0f, 0.78f)).raycastTarget = true; // 창 자체를 눌러 넘기기 + 아래 버튼이 비쳐 눌리지 않게

            var frame = EditorUIBuilder.GetOrCreateUIObject(body.transform, "FaceMask");
            var frameRect = frame.GetComponent<RectTransform>();
            frameRect.anchorMin = frameRect.anchorMax = frameRect.pivot = new Vector2(0f, 0.5f);
            frameRect.anchoredPosition = new Vector2(Padding, 0f);
            frameRect.sizeDelta = new Vector2(FaceSize, FaceSize);
            var circle = EditorUIBuilder.EnsureImage(frame, new Color(0.2f, 0.17f, 0.13f, 1f));
            circle.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(EditorUIBuilder.WhiteCirclePath);
            circle.raycastTarget = false;
            EditorUIBuilder.GetOrAddComponent<Mask>(frame).showMaskGraphic = true;
            var faceGo = EditorUIBuilder.GetOrCreateUIObject(frame.transform, "Face");
            EditorUIBuilder.SetStretch(faceGo.GetComponent<RectTransform>());
            var face = EditorUIBuilder.EnsureImage(faceGo, Color.white);
            face.raycastTarget = false;

            const float textLeft = Padding + FaceSize + Padding;
            var speaker = Text(body.transform, "Speaker", 18f, new Color(0.95f, 0.87f, 0.7f, 1f), new Vector2(textLeft, Height - 36f), new Vector2(-Padding, -10f));
            var line = Text(body.transform, "Line", 18f, Color.white, new Vector2(textLeft, 10f), new Vector2(-Padding, -38f));
            line.textWrappingMode = TextWrappingModes.Normal;

            var view = EditorUIBuilder.GetOrAddComponent<MiniTalkView>(root);
            var so = new SerializedObject(view);
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("face").objectReferenceValue = face;
            so.FindProperty("speaker").objectReferenceValue = speaker;
            so.FindProperty("line").objectReferenceValue = line;
            so.FindProperty("portraits").objectReferenceValue = portraits;
            so.ApplyModifiedProperties();
            body.SetActive(false);
        }

        private static TMP_Text Text(Transform parent, string name, float size, Color color, Vector2 offsetMin, Vector2 offsetMax)
        {
            var text = EditorUIBuilder.EnsureTextBlock(parent, name, Vector2.zero, Vector2.one, size, TextAlignmentOptions.TopLeft, color);
            text.rectTransform.offsetMin = offsetMin;
            text.rectTransform.offsetMax = offsetMax;
            text.raycastTarget = false;
            return text;
        }
    }
}
