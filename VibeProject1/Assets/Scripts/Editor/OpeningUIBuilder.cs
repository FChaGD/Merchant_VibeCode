using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// Hub 오프닝 화면(설계 141 §5.3~§5.6)을 get-or-create로 조립한다. HubSceneInstaller가 부른다.
    /// - 배경 덮개 2장: Hub 배경의 자식(모든 레이어보다 아래) - 교차 페이드.
    /// - 비네팅: 이벤트 대화 화면의 어두운 배경과 본문 사이 - 대사창이 비네팅 위에 보인다.
    /// - 획득 안내: PopupExemptLayer(모달 동안에도 보임) 좌측 상단.
    /// 전부 raycastTarget 꺼짐 - 클릭은 이벤트 대화 화면 배경이 받는다. FieldEventUIBuilder가 먼저 돌아야 한다.
    /// </summary>
    internal static class OpeningUIBuilder
    {
        private static readonly Color ForestPlaceholder = new(0.10f, 0.20f, 0.13f, 1f);

        public static void Build(Transform background, Transform modalPopups, Transform popupExemptLayer)
        {
            var current = Backdrop(background, "OpeningBackdrop");
            var next = Backdrop(background, "OpeningBackdropNext");

            var eventChoice = modalPopups.Find("EventChoice");
            var effectsGo = EditorUIBuilder.GetOrCreateUIObject(modalPopups, "OpeningEffects");
            EditorUIBuilder.SetStretch(effectsGo.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureMarker(effectsGo, OpeningUIElementIds.Effects);
            if (eventChoice != null) EditorUIBuilder.PlaceSiblingAfter(effectsGo.transform, eventChoice);
            EditorUIBuilder.DestroyChildIfExists(effectsGo.transform, "Vignette"); // 옛 자리(대화 화면 위)
            var dialogue = modalPopups.Find("EventDialogue");
            var vignetteGo = EditorUIBuilder.GetOrCreateUIObject(dialogue, "OpeningVignette");
            EditorUIBuilder.SetStretch(vignetteGo.GetComponent<RectTransform>());
            EditorUIBuilder.PlaceSiblingAfter(vignetteGo.transform, dialogue.Find("Dim"));
            var vignette = EditorUIBuilder.EnsureImage(vignetteGo, Color.black);
            vignette.sprite = GetOrCreateVignetteSprite();
            vignette.raycastTarget = false;
            vignetteGo.SetActive(false);

            var effects = EditorUIBuilder.GetOrAddComponent<OpeningEffectsView>(effectsGo);
            var so = new SerializedObject(effects);
            so.FindProperty("current").objectReferenceValue = current;
            so.FindProperty("next").objectReferenceValue = next;
            so.FindProperty("vignette").objectReferenceValue = vignette;
            so.FindProperty("dialogueDim").objectReferenceValue = dialogue.Find("Dim").GetComponent<Image>();
            so.FindProperty("dialogueGroup").objectReferenceValue = EditorUIBuilder.GetOrAddComponent<CanvasGroup>(dialogue.gameObject);
            var list = so.FindProperty("backgrounds");
            list.arraySize = 2;
            SetBackground(list.GetArrayElementAtIndex(0), "black", Color.black);
            SetBackground(list.GetArrayElementAtIndex(1), "forest", ForestPlaceholder);   // 낯선 숲 그림 생성 전 Placeholder 색
            so.ApplyModifiedProperties();

            EditorUIBuilder.DestroyChildIfExists(modalPopups, "OpeningPlate"); // 해설용 대사창은 이벤트 대화 화면으로 옮겼다(2026-12-04)

            // 획득 안내: 좌측 상단 맨 위 줄(사용자 결정 2026-12-04) - 선택 화면 설명문 상자(y .66~.90) 위 빈 공간이라 겹치지 않는다. 위에서 아래로 쌓는다.
            var noticesGo = EditorUIBuilder.GetOrCreateUIObject(popupExemptLayer, "AcquisitionNotices");
            EditorUIBuilder.SetAnchors(noticesGo.GetComponent<RectTransform>(), new Vector2(0.02f, 0.65f), new Vector2(0.30f, 0.985f));
            EditorUIBuilder.EnsureMarker(noticesGo, OpeningUIElementIds.Notices);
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
            var noticeSo = new SerializedObject(notices);
            noticeSo.FindProperty("list").objectReferenceValue = noticesGo.GetComponent<RectTransform>();
            noticeSo.FindProperty("template").objectReferenceValue = group;
            noticeSo.ApplyModifiedProperties();
        }

        private static Image Backdrop(Transform background, string name)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(background, name);
            EditorUIBuilder.SetStretch(go.GetComponent<RectTransform>());
            var image = EditorUIBuilder.EnsureImage(go, Color.black);
            image.raycastTarget = false;
            go.SetActive(false);
            return image;
        }

        private static void SetBackground(SerializedProperty entry, string key, Color color)
        {
            entry.FindPropertyRelative("Key").stringValue = key;
            entry.FindPropertyRelative("Color").colorValue = color;
        }

        // 가장자리만 어두운 원형 그라데이션(가운데 투명) - 비네팅 그림이 따로 없어 한 번 만들어 둔다.
        private const string VignettePath = "Assets/Sprites/UI/OpeningVignette.png";

        private static Sprite GetOrCreateVignetteSprite()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(VignettePath);
            if (existing != null) return existing;
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x + 0.5f) / size * 2f - 1f;
                var dy = (y + 0.5f) / size * 2f - 1f;
                var d = Mathf.Sqrt(dx * dx + dy * dy) / Mathf.Sqrt(2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d))));
            }
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(VignettePath));
            System.IO.File.WriteAllBytes(VignettePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(VignettePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(VignettePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(VignettePath);
        }
    }
}
