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
        // 모든 펄스 강조(이동 게이지·재화 HUD·메뉴 버튼)가 같은 색을 쓴다(사용자 지시, 2026-12-23).
        public static readonly Color GhostColor = new(0.95f, 0.87f, 0.7f, 1f);

        /// <summary>정해진 시간만 강조하는 패널용(이동 게이지·재화 HUD).</summary>
        public static void Build(GameObject target)
        {
            var pulse = EditorUIBuilder.GetOrAddComponent<ProgressGaugePulseView>(target);
            var pulseSo = new SerializedObject(pulse);
            pulseSo.FindProperty("highlight").objectReferenceValue = BuildHighlight(target);
            pulseSo.ApplyModifiedProperties();
        }

        /// <summary>멈출 때까지 강조하는 대상용(메뉴 탭 버튼).</summary>
        public static MenuButtonHighlightView BuildHighlight(GameObject target, bool runsWhilePaused = false, float startAlpha = 0.7f)
        {
            var ghost = EditorUIBuilder.GetOrCreateUIObject(target.transform, "PulseGhost");
            // 대상이 가로 배치 그룹이면(재화 HUD) 그룹이 크기를 0으로 잡아 버린다 - 배치에서 뺀 뒤에 패널 크기로 편다. 순서를 바꾸지 말 것.
            EditorUIBuilder.GetOrAddComponent<LayoutElement>(ghost).ignoreLayout = true;
            EditorUIBuilder.SetStretch(ghost.GetComponent<RectTransform>());
            var image = EditorUIBuilder.EnsureImage(ghost, GhostColor);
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
            so.FindProperty("introSeconds").floatValue = 0f; // 펄스가 스스로 떠오르므로 진입 연출은 없다
            so.FindProperty("introScale").floatValue = 1f;
            so.FindProperty("pulseSeconds").floatValue = 1f; // 강조 3초에 3번이 딱 맞는다
            so.FindProperty("pulseScale").floatValue = 1.15f;
            so.FindProperty("runsWhilePaused").boolValue = runsWhilePaused;
            so.FindProperty("startAlpha").floatValue = startAlpha;
            so.ApplyModifiedProperties();
            return highlight;
        }
    }
}
