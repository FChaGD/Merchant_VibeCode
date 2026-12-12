using Game.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 패널 강조 고스트(설계 145 §5.1) - 정해진 시간 동안 확대+투명 펄스. 메뉴 버튼 강조를 재사용하고, 가로로 긴 패널이라 확대 폭을 작게(1.15배) 하고 들어오는 확대는 없앤다.
    /// Field 이동 게이지와 Hub 재화 HUD(설계 149 §5.1)가 같이 쓴다.
    /// </summary>
    internal static class PulseUIBuilder
    {
        public static void Build(GameObject target)
        {
            var ghost = EditorUIBuilder.GetOrCreateUIObject(target.transform, "PulseGhost");
            // 대상이 가로 배치 그룹이면(재화 HUD) 그룹이 크기를 0으로 잡아 버린다 - 배치에서 뺀 뒤에 패널 크기로 편다. 순서를 바꾸지 말 것.
            EditorUIBuilder.GetOrAddComponent<LayoutElement>(ghost).ignoreLayout = true;
            EditorUIBuilder.SetStretch(ghost.GetComponent<RectTransform>());
            var image = EditorUIBuilder.EnsureImage(ghost, new Color(0.55f, 0.8f, 1f, 1f));
            image.sprite = EditorUIBuilder.GetOrCreateSolidSprite();
            image.raycastTarget = false;
            var group = EditorUIBuilder.GetOrAddComponent<CanvasGroup>(ghost);
            group.blocksRaycasts = false;
            group.interactable = false;
            ghost.SetActive(false);

            var highlight = EditorUIBuilder.GetOrAddComponent<MenuButtonHighlightView>(target);
            var so = new SerializedObject(highlight);
            so.FindProperty("ghost").objectReferenceValue = ghost.GetComponent<RectTransform>();
            so.FindProperty("ghostGroup").objectReferenceValue = group;
            so.FindProperty("introSeconds").floatValue = 0.2f;
            so.FindProperty("introScale").floatValue = 1f;
            so.FindProperty("pulseSeconds").floatValue = 0.9f;
            so.FindProperty("pulseScale").floatValue = 1.15f;
            so.ApplyModifiedProperties();

            var pulse = EditorUIBuilder.GetOrAddComponent<ProgressGaugePulseView>(target);
            var pulseSo = new SerializedObject(pulse);
            pulseSo.FindProperty("highlight").objectReferenceValue = highlight;
            pulseSo.ApplyModifiedProperties();
        }
    }
}
