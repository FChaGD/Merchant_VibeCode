using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 대화 화면 공용 조립(Docs/Refactor/2026-10-26_씬전용.md G-3, SE-5) - 상행 대화·이벤트 대화 조립이 스탠딩(그림 + 이름) 조립을 각자 복사하고 있었다.
    /// 화면마다 다른 것(그림 아랫변·이름 칸 윗변·글자 크기)만 인자로 받는다.
    /// </summary>
    internal static class EditorDialogueBuilder
    {
        private static readonly Color NarrationColor = new(0f, 0f, 0f, 0.72f);
        private static readonly Color EmphasisFilterColor = new(0f, 0f, 0f, 0.6f);

        public const string PortraitCatalogPath = "Assets/Prefabs/ScriptableObejct/DialoguePortraits.asset";

        /// <summary>인물 그림 자산(설계 140 §5.4) - 대화·이벤트 화면이 같은 자산을 쓴다. 없으면 빈 자산을 만든다(그림은 생성 후 등록).</summary>
        public static DialoguePortraitCatalog GetOrCreatePortraitCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<DialoguePortraitCatalog>(PortraitCatalogPath);
            if (catalog != null) return catalog;
            catalog = ScriptableObject.CreateInstance<DialoguePortraitCatalog>();
            AssetDatabase.CreateAsset(catalog, PortraitCatalogPath);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        /// <summary>
        /// 대사 출력 패널 묶음(기획 135 §4) - 넘겨받은 대사창에 해설용 대사창과 강조창(화면 전체 필터 + 중앙에 같은 모양)을 더한다. body의 맨 뒤 형제라 스탠딩 위에 그린다.
        /// </summary>
        public static DialogueWindowView BuildWindows(GameObject body, TMP_Text speaker, TMP_Text line, GameObject continueMarker, Vector2 narrationMin, Vector2 narrationMax, float fontSize)
        {
            var speech = line.transform.parent.gameObject;
            var view = EditorUIBuilder.GetOrAddComponent<DialogueWindowView>(body);
            var so = new SerializedObject(view);
            SetPanel(so.FindProperty("speech"), speech, speaker, line, continueMarker);

            var narration = BuildNarration(body.transform, "Narration", narrationMin, narrationMax, fontSize, out var narrationLine, out var narrationMarker);
            SetPanel(so.FindProperty("narration"), narration, null, narrationLine, narrationMarker);

            // 강조창은 해설용 대사창과 같은 크기로 화면 중앙(사용자 결정 2026-12-04).
            var emphasisHalf = (narrationMax - narrationMin) * 0.5f;
            var center = new Vector2(0.5f, 0.5f);
            EditorUIBuilder.DestroyChildIfExists(body.transform, "Over"); // 옛 이름
            var emphasis = EditorUIBuilder.GetOrCreateUIObject(body.transform, "Emphasis");
            EditorUIBuilder.SetStretch(emphasis.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureImage(emphasis, EmphasisFilterColor).raycastTarget = false;
            emphasis.transform.SetAsLastSibling();
            BuildNarration(emphasis.transform, "Narration", center - emphasisHalf, center + emphasisHalf, fontSize, out var emphasisLine, out var emphasisMarker).SetActive(true);
            SetPanel(so.FindProperty("emphasis"), emphasis, null, emphasisLine, emphasisMarker);
            emphasis.SetActive(false);
            so.ApplyModifiedProperties();
            return view;
        }

        private static GameObject BuildNarration(Transform parent, string name, Vector2 min, Vector2 max, float fontSize, out TMP_Text line, out GameObject marker)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(parent, name);
            EditorUIBuilder.SetAnchors(go.GetComponent<RectTransform>(), min, max);
            EditorUIBuilder.EnsureImage(go, NarrationColor).raycastTarget = false;
            line = EditorUIBuilder.EnsureTextBlock(go.transform, "Line", new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.90f), fontSize, TextAlignmentOptions.Center, Color.white);
            line.textWrappingMode = TextWrappingModes.Normal;
            var markerText = EditorUIBuilder.EnsureTextBlock(go.transform, "ContinueMarker", new Vector2(0.94f, 0.04f), new Vector2(0.99f, 0.24f), 20f, TextAlignmentOptions.Center, Color.white);
            markerText.text = "▼";
            marker = markerText.gameObject;
            go.SetActive(false);
            return go;
        }

        private static void SetPanel(SerializedProperty panel, GameObject root, TMP_Text speaker, TMP_Text line, GameObject marker)
        {
            panel.FindPropertyRelative("Root").objectReferenceValue = root;
            panel.FindPropertyRelative("Speaker").objectReferenceValue = speaker;
            panel.FindPropertyRelative("Line").objectReferenceValue = line;
            panel.FindPropertyRelative("ContinueMarker").objectReferenceValue = marker;
        }

        /// <summary>
        /// 스탠딩 자리(get-or-create). 원본 일러스트는 오른쪽 자리 기준 방향이라 왼쪽만 그림을 좌우반전한다(설계 88 §5.2) - 이름은 별도 요소라 반전되지 않는다.
        /// 저장 상태는 숨김(대화가 시작될 때 StagedDialogueView가 켠다).
        /// </summary>
        public static void BuildStanding(Transform parent, string name, Vector2 min, Vector2 max, bool flip, float figureMinY, float nameMaxY, float nameFontSize,
            out GameObject root, out Image figure, out TMP_Text nameText)
        {
            root = EditorUIBuilder.GetOrCreateUIObject(parent, name);
            EditorUIBuilder.SetAnchors(root.GetComponent<RectTransform>(), min, max);

            var figureGo = EditorUIBuilder.GetOrCreateUIObject(root.transform, "Figure");
            var figureRect = figureGo.GetComponent<RectTransform>();
            EditorUIBuilder.SetAnchors(figureRect, new Vector2(0f, figureMinY), new Vector2(1f, 1f));
            figureRect.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
            figure = EditorUIBuilder.EnsureImage(figureGo, Color.white);
            figure.raycastTarget = false;

            nameText = EditorUIBuilder.EnsureTextBlock(root.transform, "Name", new Vector2(0f, 0f), new Vector2(1f, nameMaxY), nameFontSize, TextAlignmentOptions.Center, Color.white);
            root.SetActive(false);
        }
    }
}
