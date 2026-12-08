using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 획득 안내 패널 조립(설계 141 §6, 145 §5.2) - 오프닝과 Field가 같은 모양을 쓴다. 한 인스톨러가 다른 인스톨러의 내부를 빌려 쓰지 않도록 공용으로 뺐다.
    /// 위에서 아래로 쌓이는 세로 목록 + 비활성 줄 템플릿. 입력을 막지 않는다.
    /// </summary>
    internal static class AcquisitionNoticeUIBuilder
    {
        public static AcquisitionNoticeView Build(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, string markerId)
        {
            var noticesGo = EditorUIBuilder.GetOrCreateUIObject(parent, name);
            EditorUIBuilder.SetAnchors(noticesGo.GetComponent<RectTransform>(), anchorMin, anchorMax);
            EditorUIBuilder.EnsureMarker(noticesGo, markerId);
            var layout = EditorUIBuilder.GetOrAddComponent<VerticalLayoutGroup>(noticesGo);
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var row = EditorUIBuilder.GetOrCreateUIObject(noticesGo.transform, "NoticeTemplate");
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 44f);
            EditorUIBuilder.EnsureImage(row, new Color(0f, 0f, 0f, 0.7f)).raycastTarget = false;
            var group = EditorUIBuilder.GetOrAddComponent<CanvasGroup>(row);
            group.blocksRaycasts = false;
            var rowText = EditorUIBuilder.EnsureTextBlock(row.transform, "Text", new Vector2(0.04f, 0f), new Vector2(0.96f, 1f), 22f, TextAlignmentOptions.Left, new Color(1f, 0.92f, 0.7f));
            rowText.raycastTarget = false;
            row.SetActive(false);
            var notices = EditorUIBuilder.GetOrAddComponent<AcquisitionNoticeView>(noticesGo);
            var so = new SerializedObject(notices);
            so.FindProperty("list").objectReferenceValue = noticesGo.GetComponent<RectTransform>();
            so.FindProperty("template").objectReferenceValue = group;
            so.ApplyModifiedProperties();
            return notices;
        }
    }
}
