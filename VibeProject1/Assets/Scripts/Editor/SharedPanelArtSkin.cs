using Game.Core;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// Hub·Field가 같은 빌더로 만드는 공용 패널(정비창·방향성 지시·화물 회수·이벤트 대화/선택)에 Field UI 아트(기획 118번)를 입힌다.
    /// 두 씬의 같은 패널이 다르게 보이지 않도록 한곳에서 처리한다(기획 117번에서 버튼도 같은 이유로 함께 바꿈). 요소는 패널 루트 마커 기준
    /// 상대 경로로 찾는다 - 마커가 없는 내부 요소가 많고, 이 경로는 각 빌더의 오브젝트 이름(get-or-create 기준)과 같다.
    /// </summary>
    internal static class SharedPanelArtSkin
    {
        private const float LargePanelBorderScale = 2f;
        private const float SmallPanelBorderScale = 3f;
        private const float BubbleBorderScale = 2f;
        private const float DropdownBorderScale = 4f;
        private const float ToggleBorderScale = 3f;
        private const float SlotBorderScale = 2f;

        // 말풍선 꼬리 그림은 가로로 긴 삼각형이라 기존 세로 사각형 자리(말풍선 폭의 3%)에선 거의 안 보인다 - 자리를 넓힌다.
        private const float TailWidthRatio = 0.09f;

        public static void Apply(SceneUIRoot sceneUIRoot)
        {
            var formation = Find(sceneUIRoot, FormationUIElementIds.PanelRoot);
            if (formation != null)
            {
                foreach (var path in new[] { "InfoPanel", "Palette", "Grid" }) SmallPanel(formation, path);
            }

            var tactics = Find(sceneUIRoot, TacticsUIElementIds.PanelRoot);
            if (tactics != null)
            {
                LargePanel(tactics, "Card");
                foreach (var dropdown in tactics.GetComponentsInChildren<TMP_Dropdown>(true)) ApplyDropdown(dropdown);
                foreach (var toggle in tactics.GetComponentsInChildren<Toggle>(true)) ApplyToggle(toggle);
            }

            var cargo = Find(sceneUIRoot, FieldCargoRecoveryUIElementIds.Root);
            if (cargo != null)
            {
                var rootImage = cargo.GetComponent<Image>();
                UIArtSkin.ApplySlicedFrame(rootImage, UIArtAssets.LargePanelFrame, LargePanelBorderScale);
                UIArtSkin.RecolorOwnTexts(rootImage, UIArtAssets.TextOnParchment);
                SmallPanel(cargo, "StagingArea");
                LargePanel(cargo, "DiscardDialog/Panel");
                LargePanel(cargo, "ConfirmDialog/Panel");
            }

            var dialogue = Find(sceneUIRoot, FieldEventUIElementIds.DialogueRoot);
            if (dialogue != null)
            {
                var bubble = ApplyBubble(dialogue, "Body/Bubble");
                if (bubble != null)
                {
                    ApplyTail(bubble.Find("LeftTail"), mirrored: false);
                    ApplyTail(bubble.Find("RightTail"), mirrored: true);
                }
            }

            // 주점은 Hub에만 있다.
            var probe = EditorUIBuilder.FindMarker(sceneUIRoot, TavernUIElementIds.Probe);
            if (probe != null) ApplyBubble(probe.transform, "Body/Bubble");

            var choice = Find(sceneUIRoot, FieldEventUIElementIds.ChoiceRoot);
            if (choice != null) SmallPanel(choice, "DescriptionBox");

            ApplyFormationSlotPrefab();
        }

        /// <summary>대화(이동 중)·이벤트 말풍선 공용 - 말풍선 글자(화자 이름·대사·넘김 표시)를 양피지 기준 색으로 바꾼다.</summary>
        public static Transform ApplyBubble(Transform root, string path)
        {
            var bubble = root.Find(path);
            if (bubble == null) { Debug.LogWarning($"UI 아트 적용: '{root.name}/{path}'를 찾을 수 없다."); return null; }
            var image = bubble.GetComponent<Image>();
            UIArtSkin.ApplySlicedFrame(image, UIArtAssets.SpeechBubble, BubbleBorderScale);
            foreach (var text in bubble.GetComponentsInChildren<TMP_Text>(true))
            {
                // 화자 이름은 대사와 구분되게 진한 적갈색(예전엔 금색 - 어두운 바탕 기준).
                text.color = text.name == "SpeakerName" ? new Color(0.5f, 0.15f, 0.08f, 1f) : UIArtAssets.TextOnParchment;
            }
            return bubble;
        }

        public static void SmallPanel(Transform root, string path) => Panel(root, path, UIArtAssets.PanelFrame, SmallPanelBorderScale);
        public static void LargePanel(Transform root, string path) => Panel(root, path, UIArtAssets.LargePanelFrame, LargePanelBorderScale);

        /// <summary>root 자신이 큰 패널일 때(인벤토리 팝업 본체 등) - 경로 대신 Image를 직접 받는다.</summary>
        public static void LargePanel(Image image)
        {
            UIArtSkin.ApplySlicedFrame(image, UIArtAssets.LargePanelFrame, LargePanelBorderScale);
            UIArtSkin.RecolorOwnTexts(image, UIArtAssets.TextOnParchment);
        }

        private static void Panel(Transform root, string path, string frame, float scale)
        {
            var target = root.Find(path);
            if (target == null) { Debug.LogWarning($"UI 아트 적용: '{root.name}/{path}'를 찾을 수 없다."); return; }
            var image = target.GetComponent<Image>();
            UIArtSkin.ApplySlicedFrame(image, frame, scale);
            UIArtSkin.RecolorOwnTexts(image, UIArtAssets.TextOnParchment);
        }

        // 드롭다운: 상자 = 버튼 프레임, 펼침 목록 = 작은 패널 프레임, 화살표·선택 체크 = 아이콘. 목록 항목의 선택 강조 바탕(Item Background)은 유지.
        public static void ApplyDropdown(TMP_Dropdown dropdown)
        {
            UIArtSkin.ApplySlicedFrame(dropdown.GetComponent<Image>(), UIArtAssets.ButtonFrame, DropdownBorderScale);
            if (dropdown.captionText != null) dropdown.captionText.color = UIArtAssets.TextOnParchment;
            UIArtSkin.ApplyIcon(dropdown.transform.Find("Arrow")?.GetComponent<Image>(), UIArtAssets.DropdownArrowIcon);
            if (dropdown.template != null)
            {
                UIArtSkin.ApplySlicedFrame(dropdown.template.GetComponent<Image>(), UIArtAssets.PanelFrame, SmallPanelBorderScale);
                foreach (var image in dropdown.template.GetComponentsInChildren<Image>(true))
                {
                    if (image.name == "Item Checkmark") UIArtSkin.ApplyIcon(image, UIArtAssets.CheckmarkIcon);
                }
                if (dropdown.itemText != null) dropdown.itemText.color = UIArtAssets.TextOnParchment;
            }
        }

        private static void ApplyToggle(Toggle toggle)
        {
            if (toggle.targetGraphic is Image box) UIArtSkin.ApplySlicedFrame(box, UIArtAssets.ToggleBox, ToggleBorderScale);
            if (toggle.graphic is Image check) UIArtSkin.ApplyIcon(check, UIArtAssets.CheckmarkIcon);
        }

        // 꼬리는 왼쪽을 가리키는 그림 1장 - 오른쪽은 좌우 반전으로 재사용한다(기획 118번 §6).
        private static void ApplyTail(Transform tail, bool mirrored)
        {
            if (tail == null) return;
            UIArtSkin.ApplyIcon(tail.GetComponent<Image>(), UIArtAssets.SpeechTailIcon);
            var rect = (RectTransform)tail;
            rect.anchorMin = mirrored ? new Vector2(1f - 0.005f, rect.anchorMin.y) : new Vector2(-TailWidthRatio, rect.anchorMin.y);
            rect.anchorMax = mirrored ? new Vector2(1f + TailWidthRatio, rect.anchorMax.y) : new Vector2(0.005f, rect.anchorMax.y);
            rect.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
        }

        // 정비창 배치 칸 프리팹(Hub·Field 공용). 칸 색(대열 영역 안 주황·밖 격자색·거부 점멸)은 런타임이 Image.color로 입히므로 스프라이트만 바꾼다.
        private static void ApplyFormationSlotPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FormationUIBuilder.SlotPrefabPath);
            if (prefab == null) return;
            var image = prefab.GetComponent<Image>();
            var sprite = UIArtAssets.LoadFrame(UIArtAssets.FormationSlot);
            if (image == null || sprite == null) return;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = SlotBorderScale;
            EditorUtility.SetDirty(prefab);
        }

        private static Transform Find(SceneUIRoot sceneUIRoot, string id)
        {
            var marker = EditorUIBuilder.FindMarker(sceneUIRoot, id);
            if (marker == null) Debug.LogWarning($"UI 아트 적용: '{id}' 요소를 찾을 수 없다.");
            return marker != null ? marker.transform : null;
        }
    }
}
