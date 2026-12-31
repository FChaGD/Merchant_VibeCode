using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 글자 기호(▲▼ &lt; &gt; X, 말풍선 ▼)를 테두리 없는 아이콘으로 바꾼다(설계 134 §4). Hub·Field 아트 적용의 맨 앞에서 돌아야 한다 -
    /// 뒤따르는 버튼 일괄 프레임 적용(UIArtSkin.ApplyButtonFramesUnder)은 바탕이 거의 투명하거나 글자가 없는 버튼을 건너뛰므로,
    /// 여기서 먼저 바꿔 두면 가죽 테두리가 다시 씌워지지 않는다. 구조 빌더가 재실행으로 글자·색을 되돌려도 이 단계가 다시 덮어쓴다.
    /// 대상은 UI 요소 ID로 찾는다 - 버튼 글자로 찾으면 글자가 바뀔 때 조용히 깨진다.
    /// </summary>
    internal static class SymbolIconArtSkin
    {
        private const string IconChildName = "Icon";
        private const string LabelChildName = "Label";

        // StepArrow 원본은 아래를 가리킨다. Unity Z 회전은 반시계가 + 이므로 < 는 -90, > 는 +90.
        private const float Down = 0f;
        private const float Up = 180f;
        private const float Left = -90f;
        private const float Right = 90f;

        public static void Apply(SceneUIRoot sceneUIRoot)
        {
            // 마커는 한 번만 모아 ID로 찾는다 - 대상이 20개 남짓이라 매번 UI 트리를 훑지 않게.
            var markers = new Dictionary<string, UIElementMarker>();
            foreach (var marker in sceneUIRoot.GetComponentsInChildren<UIElementMarker>(true)) markers.TryAdd(marker.Id, marker);

            // 화면 루트가 있는데 버튼이 없으면 경고한다 - 버튼 ID·구조가 바뀌면 글자 버튼이 남고 뒤의 일괄 적용이 가죽 테두리를 입혀 조용히
            // 예전 모양으로 돌아가기 때문. 화면 자체가 없는 씬(Field의 골드 환전 등)은 조용히 건너뛴다.
            Button(markers, GoldConversionUIElementIds.Root, GoldConversionUIElementIds.DecreaseButton, UIArtAssets.StepArrowIcon, Down);
            Button(markers, GoldConversionUIElementIds.Root, GoldConversionUIElementIds.IncreaseButton, UIArtAssets.StepArrowIcon, Up);
            Button(markers, InnUIElementIds.Root, InnUIElementIds.DaysDownButton, UIArtAssets.StepArrowIcon, Down);
            Button(markers, InnUIElementIds.Root, InnUIElementIds.DaysUpButton, UIArtAssets.StepArrowIcon, Up);

            foreach (var spec in InventoryPopupSpecs.All)
                Button(markers, InventoryPopupUIElementIds.Root(spec.PopupId), InventoryPopupUIElementIds.CloseButton(spec.PopupId), UIArtAssets.CloseIcon, Down);

            ApplySectionButtons(markers);

            ContinueMarker(markers, FieldUIElementIds.MovementViewRoot, "DialogueView/Body/Bubble/ContinueMarker");
            ContinueMarker(markers, FieldEventUIElementIds.DialogueRoot, "Body/Bubble/ContinueMarker");
            ContinueMarker(markers, TavernUIElementIds.Probe, "Body/Bubble/ContinueMarker");
        }

        // 구역 이동 버튼 - 인벤토리 편집 본문(InventoryPopupUIBuilder.BuildArrangementBody)을 쓰는 화면이 늘어도 여기를 고치지 않도록, 접두 목록을
        // 따로 두지 않고 씬에 있는 구역 표시(SectionLabel) 마커에서 접두를 거꾸로 얻는다. 구역 표시는 구역을 쓰는 본문(HasSections)에만 있고
        // 이전·다음 버튼과 함께 만들어진다 - 표시는 있는데 버튼이 없으면 구조가 바뀐 것이라 경고한다.
        private static void ApplySectionButtons(Dictionary<string, UIElementMarker> markers)
        {
            var labelSuffix = InventoryPopupUIElementIds.SectionLabel(string.Empty);
            var prefixes = new List<string>();
            foreach (var id in markers.Keys)
                if (id.EndsWith(labelSuffix)) prefixes.Add(id.Substring(0, id.Length - labelSuffix.Length));

            foreach (var prefix in prefixes)
            {
                var root = InventoryPopupUIElementIds.SectionLabel(prefix);
                Button(markers, root, InventoryPopupUIElementIds.SectionPrevButton(prefix), UIArtAssets.StepArrowIcon, Left);
                Button(markers, root, InventoryPopupUIElementIds.SectionNextButton(prefix), UIArtAssets.StepArrowIcon, Right);
            }
        }

        private static void Button(Dictionary<string, UIElementMarker> markers, string screenRootId, string id, string iconName, float rotationZ)
        {
            if (!markers.TryGetValue(id, out var marker))
            {
                if (markers.ContainsKey(screenRootId)) Debug.LogWarning($"기호 아이콘 적용: '{screenRootId}'는 있는데 '{id}'를 찾을 수 없다.");
                return;
            }

            EditorUIBuilder.DestroyChildIfExists(marker.transform, LabelChildName);

            // 바탕은 클릭 영역으로만 남긴다(알파 0이어도 raycast는 맞는다). 눌림·호버 색 변화는 아이콘에 보이게 대상 그래픽을 바꾼다.
            var background = marker.GetComponent<Image>();
            if (background != null)
            {
                background.sprite = null;
                background.color = new Color(1f, 1f, 1f, 0f);
            }

            var icon = EnsureIcon(marker.transform, iconName, rotationZ);
            var button = marker.GetComponent<UnityEngine.UI.Button>();
            if (button != null && icon != null) button.targetGraphic = icon;
        }

        // 런타임은 이 오브젝트를 SetActive로만 켜고 끈다 - 오브젝트는 그대로 두고 글자만 비운다. TMP와 Image는 한 오브젝트에
        // 함께 둘 수 없어(Graphic 중복) 아이콘은 자식으로 붙인다.
        private static void ContinueMarker(Dictionary<string, UIElementMarker> markers, string rootId, string path)
        {
            markers.TryGetValue(rootId, out var root);
            var target = root != null ? root.transform.Find(path) : null;
            if (target == null)
            {
                if (root != null) Debug.LogWarning($"기호 아이콘 적용: '{rootId}' 아래 '{path}'를 찾을 수 없다.");
                return;
            }

            var text = target.GetComponent<TMP_Text>();
            if (text != null) text.text = string.Empty;
            EnsureIcon(target, UIArtAssets.StepArrowIcon, Down);
        }

        // 버튼 자체를 돌리지 않고 자식 아이콘만 돌린다 - 버튼을 돌리면 직사각형 클릭 영역까지 돌아간다.
        // 부모에 맞춰 늘리고 비율 유지(preserveAspect)로 그리면 정사각 그림은 짧은 변 정사각형으로 가운데 그려진다 - 중심 기준 90° 회전에도
        // 같은 자리에 머문다.
        private static Image EnsureIcon(Transform parent, string iconName, float rotationZ)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(parent, IconChildName);
            var rect = go.GetComponent<RectTransform>();
            EditorUIBuilder.SetStretch(rect);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localRotation = Quaternion.Euler(0f, 0f, rotationZ);
            go.transform.SetAsLastSibling();

            var image = EditorUIBuilder.GetOrAddComponent<Image>(go);
            UIArtSkin.ApplyIcon(image, iconName);
            image.raycastTarget = false;
            return image;
        }
    }
}
