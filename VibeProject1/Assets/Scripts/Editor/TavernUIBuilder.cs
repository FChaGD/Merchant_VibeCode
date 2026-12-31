using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 주점 화면과 그 안의 정탐 화면·제시 창(설계 177 §6)을 get-or-create로 조립한다. 정탐 화면은 메뉴 부분을 끄고 같은 자리에 켜므로 셋 다 주점 루트 아래에 둔다.
    /// 정탐 화면의 자리: 오른쪽 열은 위부터 획득 안내·미니 대사창(선택지는 그 아래까지), 그 왼쪽 전체가 스탠딩, 아래는 대사창과 버튼 한 줄. 서로 겹치지 않게 나눈다(사용자 지시, 2026-12-31).
    /// </summary>
    internal static class TavernUIBuilder
    {
        private static readonly Color DimColor = new(0f, 0f, 0f, 0.35f);
        private static readonly Color BubbleColor = new(0f, 0f, 0f, 0.8f);
        private static readonly Color NameColor = new(1f, 0.9f, 0.6f);
        private const float RowHeight = 48f;
        // 아래 양 끝은 디버그 버튼(왼쪽 0.13까지, 오른쪽 0.92부터) 자리라 비운다.
        private const float ProbeButtonLeft = 0.14f;
        private const float ProbeButtonStep = 0.112f;
        private const float ProbeButtonWidth = 0.104f;

        // 제시 금액 조절 폭.
        private static readonly int[] MoneySteps = { -100, -10, -1, 1, 10, 100 };

        public static void Build(Transform screens, SceneUIRoot sceneUIRoot)
        {
            var root = EditorFacilityScreenBuilder.EnsureRoot(screens, EditorFacilityScreenBuilder.TavernRoot, TavernUIElementIds.Root);
            BuildMenu(root);
            BuildProbe(root);
            BuildNotices(root, sceneUIRoot);
            BuildOffer(root);
            root.gameObject.SetActive(false);
        }

        private static void BuildMenu(RectTransform root)
        {
            var menu = Stretch(root, "Menu");
            var exit = Button(menu, "ExitButton", "나가기", new Vector2(0.02f, 0.88f), new Vector2(0.14f, 0.95f));

            var contactPanel = EditorFacilityScreenBuilder.EnsurePanel(menu, "ContactPanel", "대화 상대", 0.02f, 0.24f);
            contactPanel.anchorMin = new Vector2(0.02f, 0.17f);   // 왼쪽 아래 디버그 버튼 자리를 비운다
            var contacts = List(contactPanel, "List", new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.88f));

            EditorDialogueBuilder.BuildStanding(menu, "Contact", new Vector2(0.33f, 0.18f), new Vector2(0.61f, 0.88f), flip: false, figureMinY: 0.1f, nameMaxY: 0.09f, nameFontSize: 24f, out var figureRoot, out var figure, out var figureName);
            var empty = EditorUIBuilder.EnsureTextBlock(menu, "Empty", new Vector2(0.27f, 0.45f), new Vector2(0.67f, 0.55f), 26f, TextAlignmentOptions.Center, Color.white);
            empty.text = "대화할 상대가 없다";

            var topics = new Object[4];
            for (var i = 0; i < topics.Length; i++)
            {
                var x = 0.26f + i * 0.165f;
                topics[i] = Button(menu, $"Topic{(ProbeTopic)i}", TavernPanel.TitleOf((ProbeTopic)i), new Vector2(x, 0.06f), new Vector2(x + 0.155f, 0.14f));
            }

            var keywordPanel = EditorUIBuilder.EnsureHeaderedPanel(menu, "KeywordPanel", "키워드", new Vector2(0.655f, 0.17f), new Vector2(0.98f, 0.62f), EditorUIColors.Panel, EditorUIColors.Header);
            var keywords = List(keywordPanel, "List", new Vector2(0.04f, 0.17f), new Vector2(0.96f, 0.88f));
            var keywordClose = Button(keywordPanel, "CloseButton", "닫기", new Vector2(0.3f, 0.03f), new Vector2(0.7f, 0.14f));
            keywordPanel.gameObject.SetActive(false);

            var so = new SerializedObject(EditorUIBuilder.GetOrAddComponent<TavernView>(root.gameObject));
            Set(so, "menu", menu.gameObject);
            Set(so, "exitButton", exit);
            SetList(so, "contacts", contacts);
            Set(so, "emptyLabel", empty);
            Set(so, "figureRoot", figureRoot);
            Set(so, "figure", figure);
            Set(so, "figureName", figureName);
            Set(so, "portraits", EditorDialogueBuilder.GetOrCreatePortraitCatalog());
            SetArray(so, "topicButtons", topics);
            Set(so, "keywordPanel", keywordPanel.gameObject);
            SetList(so, "keywords", keywords);
            Set(so, "keywordCloseButton", keywordClose);
            so.ApplyModifiedProperties();
        }

        private static void BuildProbe(RectTransform root)
        {
            var probe = Stretch(root, "Probe");
            EditorUIBuilder.EnsureMarker(probe.gameObject, TavernUIElementIds.Probe);
            var dim = Stretch(probe, "Dim");
            EditorUIBuilder.EnsureImage(dim.gameObject, DimColor).raycastTarget = true;
            var catcher = EditorUIBuilder.GetOrAddComponent<FieldDialogueClickCatcher>(dim.gameObject);
            var body = Stretch(probe, "Body");

            var view = EditorUIBuilder.GetOrAddComponent<ProbeView>(probe.gameObject);
            var so = new SerializedObject(view);
            // 스탠딩 구역 - 오른쪽 열을 픽셀 폭만큼 비킨다.
            var stage = EditorUIBuilder.GetOrCreateUIObject(body, "Stage").GetComponent<RectTransform>();
            EditorUIBuilder.SetAnchors(stage, new Vector2(0.02f, 0.37f), new Vector2(1f, 0.86f));
            stage.offsetMax = new Vector2(-(EditorHubLayout.RightColumnMarginPx + EditorHubLayout.RightColumnWidthPx + EditorHubLayout.RightColumnGapPx), 0f);
            var standings = so.FindProperty("standings");
            standings.arraySize = 3;
            Standing(standings, DialogueSide.Left, stage, 0f, flip: true);
            Standing(standings, DialogueSide.Right, stage, 0.68f, flip: false);
            Standing(standings, DialogueSide.Center, stage, 0.34f, flip: false);

            var bubble = EditorUIBuilder.GetOrCreateUIObject(body, "Bubble");
            EditorUIBuilder.SetAnchors(bubble.GetComponent<RectTransform>(), new Vector2(0.18f, 0.14f), new Vector2(0.82f, 0.36f));
            EditorUIBuilder.EnsureImage(bubble, BubbleColor).raycastTarget = false;
            var speaker = EditorUIBuilder.EnsureTextBlock(bubble.transform, "SpeakerName", new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.94f), 24f, TextAlignmentOptions.Left, NameColor);
            var line = EditorUIBuilder.EnsureTextBlock(bubble.transform, "Line", new Vector2(0.04f, 0.08f), new Vector2(0.94f, 0.74f), 26f, TextAlignmentOptions.TopLeft, Color.white);
            line.textWrappingMode = TextWrappingModes.Normal;
            var marker = EditorUIBuilder.EnsureTextBlock(bubble.transform, "ContinueMarker", new Vector2(0.93f, 0.04f), new Vector2(0.98f, 0.20f), 20f, TextAlignmentOptions.Center, Color.white);
            marker.text = "▼";
            var windows = EditorDialogueBuilder.BuildWindows(body.gameObject, speaker, line, marker.gameObject, new Vector2(0.22f, 0.14f), new Vector2(0.78f, 0.34f), 28f);

            // 선택지는 행동 버튼을 누른 뒤에만 나오고 그때 미니 대사창은 닫혀 있어 그 자리를 이어 쓴다.
            var options = List(probe, "Options", new Vector2(1f, 0.38f), new Vector2(1f, 0.62f), background: false);
            var optionsRect = (RectTransform)probe.Find("Options");
            optionsRect.offsetMin = new Vector2(-(EditorHubLayout.RightColumnMarginPx + EditorHubLayout.RightColumnWidthPx), 0f);
            optionsRect.offsetMax = new Vector2(-EditorHubLayout.RightColumnMarginPx, 0f);

            var actions = new Object[ProbeStats.Count];
            for (var i = 0; i < actions.Length; i++)
            {
                actions[i] = ProbeButton(probe, $"Action{(ProbeAction)i}", TavernPanel.TitleOf((ProbeAction)i), i + 1);
            }
            Set(so, "body", body.gameObject);
            Set(so, "clickCatcher", catcher);
            Set(so, "windows", windows);
            Set(so, "portraits", EditorDialogueBuilder.GetOrCreatePortraitCatalog());
            SetList(so, "options", options);
            SetArray(so, "actionButtons", actions);
            Set(so, "backButton", ProbeButton(probe, "BackButton", "이전", 0));
            Set(so, "interruptButton", ProbeButton(probe, "InterruptButton", "중단", ProbeStats.Count + 1));
            so.ApplyModifiedProperties();
            probe.gameObject.SetActive(false);
        }

        private static Button ProbeButton(RectTransform probe, string name, string text, int slot)
        {
            var x = ProbeButtonLeft + slot * ProbeButtonStep;
            return Button(probe, name, text, new Vector2(x, 0.03f), new Vector2(x + ProbeButtonWidth, 0.11f));
        }

        private static void Standing(SerializedProperty standings, DialogueSide side, Transform stage, float x, bool flip)
        {
            EditorDialogueBuilder.BuildStanding(stage, $"{side}Standing", new Vector2(x, 0f), new Vector2(x + 0.32f, 1f), flip, figureMinY: 0.1f, nameMaxY: 0.09f, nameFontSize: 22f, out var root, out var figure, out var nameText);
            var element = standings.GetArrayElementAtIndex((int)side);
            element.FindPropertyRelative("Root").objectReferenceValue = root;
            element.FindPropertyRelative("Figure").objectReferenceValue = figure;
            element.FindPropertyRelative("Name").objectReferenceValue = nameText;
        }

        // 공용 획득 안내(왼쪽 위)는 상대 목록·왼쪽 스탠딩을 덮어, 시설 화면에서 비어 있는 단축 버튼 묶음 자리에 따로 둔다.
        private static void BuildNotices(RectTransform root, SceneUIRoot sceneUIRoot)
        {
            var notices = AcquisitionNoticeUIBuilder.Build(root, "Notices", new Vector2(1f, 1f - EditorHubLayout.InventoryShortcutsHeightRatio(sceneUIRoot)), Vector2.one, TavernUIElementIds.Notices);
            var rect = (RectTransform)notices.transform;
            rect.offsetMin = new Vector2(-(EditorHubLayout.RightColumnMarginPx + EditorHubLayout.RightColumnWidthPx), -EditorHubLayout.InventoryShortcutTopInsetPx);
            rect.offsetMax = new Vector2(-EditorHubLayout.RightColumnMarginPx, -EditorHubLayout.InventoryShortcutTopInsetPx);
        }

        private static void BuildOffer(RectTransform root)
        {
            var offer = Stretch(root, "Offer");
            EditorUIBuilder.EnsureMarker(offer.gameObject, TavernUIElementIds.Offer);
            EditorUIBuilder.EnsureImage(offer.gameObject, EditorUIColors.Dim).raycastTarget = true;

            var panel = EditorUIBuilder.EnsureHeaderedPanel(offer, "Panel", string.Empty, new Vector2(0.32f, 0.12f), new Vector2(0.68f, 0.82f), EditorUIColors.Panel, EditorUIColors.Header);
            var title = panel.Find("Header").GetComponentInChildren<TMP_Text>(true);
            var talk = Button(panel, "TalkButton", "말로 한다", new Vector2(0.05f, 0.75f), new Vector2(0.95f, 0.87f));

            var money = EditorUIBuilder.GetOrCreateUIObject(panel, "MoneyRow").GetComponent<RectTransform>();
            EditorUIBuilder.SetAnchors(money, new Vector2(0.05f, 0.66f), new Vector2(0.95f, 0.88f));
            var amount = EditorUIBuilder.EnsureTextBlock(money, "Amount", new Vector2(0f, 0.52f), new Vector2(0.62f, 1f), 26f, TextAlignmentOptions.Center, Color.black);
            var offerMoney = Button(money, "OfferMoneyButton", "디냘 제시", new Vector2(0.64f, 0.54f), new Vector2(1f, 1f));
            var steps = new Object[MoneySteps.Length];
            for (var i = 0; i < steps.Length; i++)
            {
                var x = i / (float)steps.Length;
                steps[i] = Button(money, $"Step{i}", MoneySteps[i].ToString("+0;-0"), new Vector2(x + 0.005f, 0f), new Vector2(x + 1f / steps.Length - 0.005f, 0.46f));
            }

            var items = List(panel, "Items", new Vector2(0.05f, 0.15f), new Vector2(0.95f, 0.64f));
            var empty = EditorUIBuilder.EnsureTextBlock(panel, "Empty", new Vector2(0.05f, 0.35f), new Vector2(0.95f, 0.45f), 22f, TextAlignmentOptions.Center, Color.black);
            empty.text = "제시할 물건이 없다";
            var close = Button(panel, "CloseButton", "취소", new Vector2(0.3f, 0.03f), new Vector2(0.7f, 0.12f));

            var so = new SerializedObject(EditorUIBuilder.GetOrAddComponent<ProbeOfferView>(offer.gameObject));
            Set(so, "title", title);
            Set(so, "closeButton", close);
            Set(so, "talkButton", talk);
            Set(so, "moneyRow", money.gameObject);
            Set(so, "amountLabel", amount);
            SetArray(so, "stepButtons", steps);
            var stepValues = so.FindProperty("steps");
            stepValues.arraySize = MoneySteps.Length;
            for (var i = 0; i < MoneySteps.Length; i++) stepValues.GetArrayElementAtIndex(i).intValue = MoneySteps[i];
            Set(so, "moneyButton", offerMoney);
            SetList(so, "items", items);
            Set(so, "emptyLabel", empty);
            so.ApplyModifiedProperties();
            offer.gameObject.SetActive(false);
        }

        // 세로 스크롤 목록 + 줄 원본(비활성).
        private static (RectTransform content, FieldEventOptionView template) List(Transform parent, string name, Vector2 min, Vector2 max, bool background = true)
        {
            var area = EditorUIBuilder.GetOrCreateUIObject(parent, name);
            EditorUIBuilder.SetAnchors(area.GetComponent<RectTransform>(), min, max);
            if (background) EditorUIBuilder.EnsureImage(area, EditorUIColors.List);
            var (viewport, contentGo) = EditorUIBuilder.CreateViewportAndContent(area.transform);
            // 선택지 목록은 줄이 없는 동안 뒤의 대사 넘기기 클릭을 막으면 안 된다.
            viewport.GetComponent<Image>().raycastTarget = background;
            var content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var layout = EditorUIBuilder.GetOrAddComponent<VerticalLayoutGroup>(contentGo);
            layout.spacing = 6f;
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            EditorUIBuilder.GetOrAddComponent<ContentSizeFitter>(contentGo).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            EditorUIBuilder.ConfigureScrollRect(area, viewport, content, horizontal: false, vertical: true);

            var row = EditorUIBuilder.GetOrCreateUIObject(area.transform, "RowTemplate");
            EditorUIBuilder.EnsureImage(row, EditorUIColors.Row);
            var button = EditorUIBuilder.EnsureButton(row);
            EditorUIBuilder.GetOrAddComponent<LayoutElement>(row).preferredHeight = RowHeight;
            var label = EditorUIBuilder.EnsureLabel(row.transform, string.Empty, autoSize: true, minFontSize: 12f, maxFontSize: 22f);
            label.raycastTarget = false;
            var template = EditorUIBuilder.GetOrAddComponent<FieldEventOptionView>(row);
            var so = new SerializedObject(template);
            Set(so, "button", button);
            Set(so, "label", label);
            Set(so, "group", EditorUIBuilder.GetOrAddComponent<CanvasGroup>(row));
            so.ApplyModifiedProperties();
            row.SetActive(false);
            return (content, template);
        }

        private static RectTransform Stretch(Transform parent, string name)
        {
            var rect = EditorUIBuilder.GetOrCreateUIObject(parent, name).GetComponent<RectTransform>();
            EditorUIBuilder.SetStretch(rect);
            return rect;
        }

        // 화면 컴포넌트가 직렬화 참조로 들어 마커를 붙이지 않는다.
        private static Button Button(RectTransform parent, string name, string text, Vector2 min, Vector2 max)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(parent, name);
            EditorUIBuilder.SetAnchors(go.GetComponent<RectTransform>(), min, max);
            EditorUIBuilder.EnsureImage(go, EditorUIColors.Button);
            EditorUIBuilder.EnsureLabel(go.transform, text, autoSize: true, minFontSize: 12f, maxFontSize: 26f);
            return EditorUIBuilder.EnsureButton(go);
        }

        private static void Set(SerializedObject so, string property, Object value) => so.FindProperty(property).objectReferenceValue = value;

        private static void SetArray(SerializedObject so, string property, Object[] values)
        {
            var array = so.FindProperty(property);
            array.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void SetList(SerializedObject so, string property, (RectTransform content, FieldEventOptionView template) list)
        {
            so.FindProperty(property + ".content").objectReferenceValue = list.content;
            so.FindProperty(property + ".template").objectReferenceValue = list.template;
        }
    }
}
