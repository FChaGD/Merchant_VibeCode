using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>정보·지식 탭 화면(설계 159 §6)을 메뉴 페이지 안에 get-or-create로 조립한다. 메뉴 캔버스가 픽셀 고정이라 목록 너비만 고정하고 내용은 남는 너비를 쓴다.</summary>
    internal static class JournalPageUIBuilder
    {
        private static readonly Color Area = new(0.16f, 0.13f, 0.10f, 1f);
        private static readonly Color Row = new(0.27f, 0.22f, 0.17f, 1f);
        private static readonly Color Accent = new(0.95f, 0.87f, 0.70f, 1f);
        private static readonly Color Muted = new(0.80f, 0.72f, 0.58f, 1f);
        private const float ListWidth = 280f;
        private const float Gap = 16f;
        private const float RowHeight = 40f;
        private const float HeaderHeight = 32f;
        private const float IconInset = 20f;

        /// <param name="margin">화면 가장자리 여백.</param>
        /// <param name="top">탭 줄 아래 시작 위치(위에서부터).</param>
        public static JournalPageView Build(Transform page, float margin, float top)
        {
            var list = ScrollArea(page, "List", Vector2.zero, new Vector2(0f, 1f), new Vector2(margin, margin), new Vector2(margin + ListWidth, -top), 12, 6f);
            var detail = ScrollArea(page, "Detail", Vector2.zero, Vector2.one, new Vector2(margin + ListWidth + Gap, margin), new Vector2(-margin, -top), 28, 16f);

            var templates = EditorUIBuilder.GetOrCreateUIObject(page, "Templates");
            var header = Text(templates.transform, "HeaderTemplate", 18f, Muted, TextAlignmentOptions.BottomLeft);
            EditorUIBuilder.GetOrAddComponent<LayoutElement>(header.gameObject).minHeight = HeaderHeight;
            var row = BuildRow(templates.transform);
            templates.SetActive(false);

            var title = Text(detail, "Title", 30f, Color.white, TextAlignmentOptions.TopLeft);
            var flavor = Text(detail, "Flavor", 21f, Muted, TextAlignmentOptions.TopLeft);
            var body = Text(detail, "Body", 21f, Color.white, TextAlignmentOptions.TopLeft);
            body.paragraphSpacing = 30f;

            var view = EditorUIBuilder.GetOrAddComponent<JournalPageView>(page.gameObject);
            var so = new SerializedObject(view);
            so.FindProperty("listContent").objectReferenceValue = list;
            so.FindProperty("headerTemplate").objectReferenceValue = header;
            so.FindProperty("rowTemplate").objectReferenceValue = row;
            so.FindProperty("detailContent").objectReferenceValue = detail;
            so.FindProperty("titleLabel").objectReferenceValue = title;
            so.FindProperty("flavorLabel").objectReferenceValue = flavor;
            so.FindProperty("bodyLabel").objectReferenceValue = body;
            so.ApplyModifiedProperties();
            return view;
        }

        private static JournalRowView BuildRow(Transform parent)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(parent, "RowTemplate");
            EditorUIBuilder.EnsureImage(go, Row);
            var button = EditorUIBuilder.EnsureButton(go);
            EditorUIBuilder.GetOrAddComponent<LayoutElement>(go).minHeight = RowHeight;
            var outline = EditorUIBuilder.GetOrAddComponent<Outline>(go);
            outline.effectColor = Accent;
            outline.effectDistance = new Vector2(2f, -2f);
            outline.enabled = false;

            var label = EditorUIBuilder.EnsureLabel(go.transform, string.Empty, autoSize: true, minFontSize: 12f, maxFontSize: 20f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = Color.white;
            label.raycastTarget = false;
            label.rectTransform.offsetMin = new Vector2(16f, 0f);
            label.rectTransform.offsetMax = new Vector2(-(IconInset * 2f), 0f);
            // 줄의 글자는 흰색이라 기본 진하기면 베이지에 묻힌다 - 강조 중에도 읽히게 옅게 한다.
            var highlight = PulseUIBuilder.BuildHighlight(go, runsWhilePaused: true, startAlpha: 0.35f);
            var newIcon = NewIconUIBuilder.Build(go.transform, new Vector2(1f, 0.5f), new Vector2(-IconInset, 0f));

            var view = EditorUIBuilder.GetOrAddComponent<JournalRowView>(go);
            var so = new SerializedObject(view);
            so.FindProperty("button").objectReferenceValue = button;
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("selectionOutline").objectReferenceValue = outline;
            so.FindProperty("highlight").objectReferenceValue = highlight;
            so.FindProperty("newIcon").objectReferenceValue = newIcon;
            so.ApplyModifiedProperties();
            return view;
        }

        private static RectTransform ScrollArea(Transform page, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, int padding, float spacing)
        {
            var area = EditorUIBuilder.GetOrCreateUIObject(page, name);
            var rect = area.GetComponent<RectTransform>();
            EditorUIBuilder.SetAnchors(rect, anchorMin, anchorMax);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            EditorUIBuilder.EnsureImage(area, Area);

            var (viewport, content) = EditorUIBuilder.CreateViewportAndContent(rect);
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = Vector2.one;
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = Vector2.zero;
            var layout = EditorUIBuilder.GetOrAddComponent<VerticalLayoutGroup>(content);
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            EditorUIBuilder.GetOrAddComponent<ContentSizeFitter>(content).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            EditorUIBuilder.ConfigureScrollRect(area, viewport, contentRect, horizontal: false, vertical: true);
            return contentRect;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, float size, Color color, TextAlignmentOptions alignment)
        {
            var text = EditorUIBuilder.EnsureTextBlock(parent, name, Vector2.zero, Vector2.one, size, alignment, color);
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }
    }
}
