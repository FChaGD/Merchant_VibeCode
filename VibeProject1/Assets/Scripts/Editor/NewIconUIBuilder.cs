using TMPro;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>안 본 항목 표시(설계 159 §5) - 메뉴 탭 버튼과 항목 줄이 같이 쓴다. 전용 그림이 생기면 대체할 임시 아이콘(Placeholder)이다.</summary>
    internal static class NewIconUIBuilder
    {
        public const float Size = 22f;
        private static readonly Color Background = new(0.85f, 0.32f, 0.16f, 1f);

        /// <param name="anchor">부모에서 아이콘 가운데가 놓일 기준점.</param>
        public static GameObject Build(Transform parent, Vector2 anchor, Vector2 offset)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(parent, "NewIcon");
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = offset;
            rect.sizeDelta = new Vector2(Size, Size);
            var image = EditorUIBuilder.EnsureImage(go, Background);
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(EditorUIBuilder.WhiteCirclePath);
            image.raycastTarget = false;
            // 고르지 않은 탭 버튼은 흐리게 그려진다 - 표시는 흐려지지 않게 한다.
            var group = EditorUIBuilder.GetOrAddComponent<CanvasGroup>(go);
            group.ignoreParentGroups = true;
            group.blocksRaycasts = false;
            group.interactable = false;

            var label = EditorUIBuilder.EnsureLabel(go.transform, "N", autoSize: false, minFontSize: 14f, maxFontSize: 14f);
            label.fontSize = 14f;
            label.fontStyle = FontStyles.Bold;
            label.color = Color.white;
            label.raycastTarget = false;
            go.transform.SetAsLastSibling();
            go.SetActive(false);
            return go;
        }
    }
}
