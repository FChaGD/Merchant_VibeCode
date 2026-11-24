using Game.Core;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 인벤토리 팝업 1개의 화면 요소를 get-or-create로 조립한다(Docs/설계/40번 §7). 팝업 4종이 같은 구조를
    /// 공유하므로 특정 인스톨러(HubSceneInstaller) 내부 메서드로 두지 않고 별도 유틸리티로 뽑았다 - 다른 씬의
    /// 인스톨러가 쓰게 되더라도 인스톨러끼리 서로의 내부에 의존하지 않는다. 저수준 조립은 EditorUIBuilder에 위임한다.
    /// 요소 ID는 InventoryPopupUIElementIds(런타임 바인더 InventoryPopupElements와 공유)를 쓴다. 제목·기본 위치·임시 보관
    /// 여부는 런타임 배선과 같은 InventoryPopupSpec에서 읽는다(Docs/설계/42번 §4.4).
    /// </summary>
    internal static class InventoryPopupUIBuilder
    {
        private static readonly Color DiscardMarkColor = new(0.9f, 0.1f, 0.1f, 0.45f);

        // 임시 보관이 있으면 그리드 오른쪽을 임시 보관 영역에 내주고, 없으면 그리드가 창 폭 전체를 쓴다.
        private const float GridRightWithStaging = 0.72f;
        private const float GridRightWithoutStaging = 0.98f;
        // 임시 보관 보이는 영역의 안쪽 여백(px) - 작은 패널 프레임 테두리(36px 저장본 / 배율 3 = 12px)보다 약간 크게.
        private const float StagingViewportInset = 14f;

        public static void Build(Transform parent, InventoryPopupSpec spec)
        {
            var popupId = spec.PopupId;
            var root = EditorUIBuilder.GetOrCreateUIObject(parent, $"InventoryPopup_{popupId}");
            var rootRect = root.GetComponent<RectTransform>();
            // 기본 위치(기획 39번 §4.4, 41번 §4.1). 이후 위치는 창 드래그로 바뀌고 런타임에만 기억한다.
            EditorUIBuilder.SetAnchors(rootRect, spec.DefaultAnchorMin, spec.DefaultAnchorMax);
            EditorUIBuilder.EnsureImage(root, EditorUIColors.Panel);

            BuildTitleBar(rootRect, popupId, spec.Title);
            BuildCloseButton(rootRect, popupId);
            BuildArrangementBody(rootRect, popupId, spec.HasStaging, spec.HasSections);

            // 런타임 패널이 등록될 때 숨기지만, 씬 편집 화면에서 다른 UI를 가리지 않도록 저장 상태도 비활성.
            root.SetActive(false);
        }

        /// <summary>
        /// 그리드 편집 본문(그리드·임시 보관·자동 정렬·안내 줄·템플릿·드래그 레이어)을 root 안에 조립한다(Docs/설계/50번 §6.4).
        /// 인벤토리 팝업과 무역품 구매 화면의 고정 패널이 함께 쓴다. root 윗부분(0.9 이상)은 호출자의 제목 줄 자리로 비워 둔다.
        /// root 자체에 편집 화면 루트 마커와 빈 곳 클릭(선택 해제) 릴레이를 붙인다.
        /// 섹션(마차)을 쓰는 화면은 상단 물류품 배치(아이템 정보 우측 세로, 임시 보관 하단 가로, 스테퍼·마차 표기 - 기획 63번 §3.6)로,
        /// 나머지는 기존 배치로 조립한다(설계 64번 §7.2 - 나머지 팝업 3종은 범위 밖이라 유지).
        /// </summary>
        public static void BuildArrangementBody(RectTransform root, string prefix, bool hasStaging, bool hasSections)
        {
            EditorUIBuilder.GetOrAddComponent<PointerClickRelay>(root.gameObject);
            EditorUIBuilder.EnsureMarker(root.gameObject, InventoryPopupUIElementIds.Root(prefix));

            if (hasSections)
            {
                BuildCargoLayout(root, prefix, hasStaging);
            }
            else
            {
                BuildClassicLayout(root, prefix, hasStaging);
            }
            BuildTemplates(root, prefix);

            // 드래그 고스트는 다른 요소(임시 보관 목록 마스크 포함) 위에 그려져야 한다 - 항상 마지막 자식.
            var dragLayer = EditorUIBuilder.GetOrCreateUIObject(root, "DragLayer");
            EditorUIBuilder.SetStretch(dragLayer.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureMarker(dragLayer, InventoryPopupUIElementIds.DragLayer(prefix));
            dragLayer.transform.SetAsLastSibling();

            // 대화상자가 떠 있는 동안은 드래그가 시작될 수 없으므로 드래그 레이어보다 위에 둬도 된다.
            BuildDiscardDialog(root, prefix);
        }

        // 기존 배치: 그리드(임시 보관이 있으면 오른쪽을 내줌) + 하단 자동 정렬·정보 줄.
        private static void BuildClassicLayout(RectTransform root, string prefix, bool hasStaging)
        {
            RemoveSectionControls(root);

            BuildGridArea(root, prefix, new Vector2(0.02f, 0.13f), new Vector2(hasStaging ? GridRightWithStaging : GridRightWithoutStaging, 0.88f));
            if (hasStaging)
            {
                BuildStagingArea(root, prefix, new Vector2(0.74f, 0.83f), new Vector2(0.98f, 0.88f), new Vector2(0.74f, 0.13f), new Vector2(0.98f, 0.83f), horizontal: false);
            }
            else
            {
                RemoveStaging(root);
            }
            BuildSortButton(root, prefix, new Vector2(0.02f, 0.02f), new Vector2(0.2f, 0.11f));
            // 버리기(설계 102번 §5.1) - 정렬 오른쪽에 쓰레기통, 정보 줄 오른쪽 끝에 선택 버리기 확인/취소.
            BuildDiscardButtons(root, prefix,
                new Vector2(0.22f, 0.02f), new Vector2(0.32f, 0.11f),
                new Vector2(0.70f, 0.02f), new Vector2(0.83f, 0.11f),
                new Vector2(0.85f, 0.02f), new Vector2(0.98f, 0.11f));
            BuildInfo(root, prefix, new Vector2(0.34f, 0.02f), new Vector2(0.68f, 0.11f), TextAlignmentOptions.MidlineLeft);
        }

        // 상단 물류품 배치(기획 63번 §3.6, 설계 64번 §7.2 - 비율 잠정).
        private static void BuildCargoLayout(RectTransform root, string prefix, bool hasStaging)
        {
            var label = EditorUIBuilder.GetOrCreateUIObject(root, "SectionLabel");
            EditorUIBuilder.SetAnchors(label.GetComponent<RectTransform>(), new Vector2(0.10f, 0.82f), new Vector2(0.66f, 0.88f));
            var labelText = EditorUIBuilder.EnsureLabel(label.transform, string.Empty, autoSize: true, minFontSize: 10f, maxFontSize: 22f);
            EditorUIBuilder.EnsureMarker(labelText.gameObject, InventoryPopupUIElementIds.SectionLabel(prefix));

            BuildStepper(root, "SectionPrevButton", "<", InventoryPopupUIElementIds.SectionPrevButton(prefix), new Vector2(0.02f, 0.45f), new Vector2(0.08f, 0.60f));
            BuildStepper(root, "SectionNextButton", ">", InventoryPopupUIElementIds.SectionNextButton(prefix), new Vector2(0.68f, 0.45f), new Vector2(0.74f, 0.60f));
            BuildGridArea(root, prefix, new Vector2(0.10f, 0.30f), new Vector2(0.66f, 0.81f));

            if (hasStaging)
            {
                BuildStagingArea(root, prefix, new Vector2(0.02f, 0.255f), new Vector2(0.30f, 0.29f), new Vector2(0.02f, 0.02f), new Vector2(0.74f, 0.25f), horizontal: true);
            }
            else
            {
                RemoveStaging(root);
            }
            // 버리기(설계 102번 §5.1) - 정렬 위에 쓰레기통, 그 위에 선택 버리기 확인/취소(좌우 반분).
            BuildDiscardButtons(root, prefix,
                new Vector2(0.76f, 0.13f), new Vector2(0.98f, 0.21f),
                new Vector2(0.76f, 0.22f), new Vector2(0.865f, 0.30f),
                new Vector2(0.875f, 0.22f), new Vector2(0.98f, 0.30f));
            BuildInfo(root, prefix, new Vector2(0.76f, 0.31f), new Vector2(0.98f, 0.88f), TextAlignmentOptions.TopLeft);
            BuildSortButton(root, prefix, new Vector2(0.76f, 0.02f), new Vector2(0.98f, 0.12f));
        }

        // 드래그 중 호버 전환(HoverRepeatTrigger)을 버튼과 같은 오브젝트에 붙인다 - 런타임이 같은 요소 Id로 둘 다 찾는다.
        private static void BuildStepper(RectTransform root, string name, string text, string elementId, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(root, name);
            EditorUIBuilder.SetAnchors(go.GetComponent<RectTransform>(), anchorMin, anchorMax);
            EditorUIBuilder.EnsureImage(go, EditorUIColors.Button);
            EditorUIBuilder.EnsureButton(go);
            EditorUIBuilder.GetOrAddComponent<HoverRepeatTrigger>(go);
            EditorUIBuilder.EnsureLabel(go.transform, text, autoSize: true, minFontSize: 10f, maxFontSize: 28f);
            EditorUIBuilder.EnsureMarker(go, elementId);
        }

        // 배치를 바꿔 재실행할 때 이전 실행이 만든 요소가 남지 않게 정리한다(재실행 안전성).
        private static void RemoveSectionControls(RectTransform root)
        {
            EditorUIBuilder.DestroyChildIfExists(root, "SectionLabel");
            EditorUIBuilder.DestroyChildIfExists(root, "SectionPrevButton");
            EditorUIBuilder.DestroyChildIfExists(root, "SectionNextButton");
        }

        private static void RemoveStaging(RectTransform root)
        {
            EditorUIBuilder.DestroyChildIfExists(root, "StagingHeader");
            EditorUIBuilder.DestroyChildIfExists(root, "StagingArea");
        }

        private static void BuildTitleBar(RectTransform root, string popupId, string title)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(root, "TitleBar");
            EditorUIBuilder.SetAnchors(go.GetComponent<RectTransform>(), new Vector2(0f, 0.9f), Vector2.one);
            EditorUIBuilder.EnsureImage(go, EditorUIColors.Header);
            var window = EditorUIBuilder.GetOrAddComponent<DraggableWindow>(go);
            var so = new SerializedObject(window);
            so.FindProperty("window").objectReferenceValue = root;
            so.ApplyModifiedProperties();
            EditorUIBuilder.EnsureLabel(go.transform, title, autoSize: true, minFontSize: 12f, maxFontSize: 26f);
            EditorUIBuilder.EnsureMarker(go, InventoryPopupUIElementIds.TitleBar(popupId));
        }

        private static void BuildCloseButton(RectTransform root, string popupId)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(root, "CloseButton");
            EditorUIBuilder.SetAnchors(go.GetComponent<RectTransform>(), new Vector2(0.93f, 0.91f), new Vector2(0.99f, 0.99f));
            EditorUIBuilder.EnsureImage(go, EditorUIColors.Button);
            EditorUIBuilder.EnsureButton(go);
            EditorUIBuilder.EnsureLabel(go.transform, "X", autoSize: true, minFontSize: 10f, maxFontSize: 24f);
            EditorUIBuilder.EnsureMarker(go, InventoryPopupUIElementIds.CloseButton(popupId));
        }

        private static void BuildGridArea(RectTransform root, string popupId, Vector2 anchorMin, Vector2 anchorMax)
        {
            var area = EditorUIBuilder.GetOrCreateUIObject(root, "GridArea");
            EditorUIBuilder.SetAnchors(area.GetComponent<RectTransform>(), anchorMin, anchorMax);
            EditorUIBuilder.EnsureMarker(area, InventoryPopupUIElementIds.GridArea(popupId));

            var cells = EditorUIBuilder.GetOrCreateUIObject(area.transform, "Cells");
            EditorUIBuilder.SetStretch(cells.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureMarker(cells, InventoryPopupUIElementIds.GridCells(popupId));

            var items = EditorUIBuilder.GetOrCreateUIObject(area.transform, "Items");
            EditorUIBuilder.SetStretch(items.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureMarker(items, InventoryPopupUIElementIds.GridItems(popupId));
            items.transform.SetAsLastSibling(); // 아이템은 칸 위에 그린다.
        }

        // horizontal: 하단 가로 목록(상단 물류품, 기획 63번 §3.6) / 세로 목록(기존 배치).
        private static void BuildStagingArea(RectTransform root, string popupId, Vector2 headerMin, Vector2 headerMax, Vector2 areaMin, Vector2 areaMax, bool horizontal)
        {
            var header = EditorUIBuilder.GetOrCreateUIObject(root, "StagingHeader");
            EditorUIBuilder.SetAnchors(header.GetComponent<RectTransform>(), headerMin, headerMax);
            var headerLabel = EditorUIBuilder.EnsureLabel(header.transform, "임시 보관", autoSize: true, minFontSize: 10f, maxFontSize: 20f);
            headerLabel.alignment = horizontal ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;

            var area = EditorUIBuilder.GetOrCreateUIObject(root, "StagingArea");
            var areaRect = area.GetComponent<RectTransform>();
            EditorUIBuilder.SetAnchors(areaRect, areaMin, areaMax);
            EditorUIBuilder.EnsureImage(area, EditorUIColors.List);
            EditorUIBuilder.EnsureMarker(area, InventoryPopupUIElementIds.StagingArea(popupId));

            var (viewport, content) = EditorUIBuilder.CreateViewportAndContent(areaRect);
            // 보이는 영역(마스크)을 영역 프레임 테두리 안쪽으로 줄인다 - 영역 전체를 쓰면 스크롤된 물품이 프레임 테두리 위로 겹쳐
            // 패널을 뚫고 나간 것처럼 보인다(2026-11-24, 기획 118 작은 패널 프레임 테두리 12px).
            viewport.offsetMin = new Vector2(StagingViewportInset, StagingViewportInset);
            viewport.offsetMax = new Vector2(-StagingViewportInset, -StagingViewportInset);
            var contentRect = content.GetComponent<RectTransform>();
            if (horizontal)
            {
                // 왼쪽 고정·세로 늘림 - 폭은 런타임(InventoryStagingView)이 목록 길이에 맞춰 정한다.
                contentRect.anchorMin = new Vector2(0f, 0f);
                contentRect.anchorMax = new Vector2(0f, 1f);
                contentRect.pivot = new Vector2(0f, 0.5f);
            }
            else
            {
                // 위쪽 고정·가로 늘림 - 높이는 런타임이 목록 길이에 맞춰 정한다.
                contentRect.anchorMin = new Vector2(0f, 1f);
                contentRect.anchorMax = new Vector2(1f, 1f);
                contentRect.pivot = new Vector2(0.5f, 1f);
            }
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 0f);
            EditorUIBuilder.EnsureMarker(content, InventoryPopupUIElementIds.StagingContent(popupId));
            EditorUIBuilder.ConfigureScrollRect(area, viewport, contentRect, horizontal: horizontal, vertical: !horizontal);
        }

        private static void BuildSortButton(RectTransform root, string popupId, Vector2 anchorMin, Vector2 anchorMax)
        {
            var sort = EditorUIBuilder.GetOrCreateUIObject(root, "SortButton");
            EditorUIBuilder.SetAnchors(sort.GetComponent<RectTransform>(), anchorMin, anchorMax);
            EditorUIBuilder.EnsureImage(sort, EditorUIColors.Button);
            EditorUIBuilder.EnsureButton(sort);
            EditorUIBuilder.EnsureLabel(sort.transform, "자동 정렬", autoSize: true, minFontSize: 10f, maxFontSize: 22f);
            EditorUIBuilder.EnsureMarker(sort, InventoryPopupUIElementIds.SortButton(popupId));
        }

        // 쓰레기통은 글자 버튼("버림") - 아이콘은 아이콘 작업 때 교체(설계 102번 §5.1). 쓰레기통 영역이 드래그 버리기 드롭 대상을 겸한다.
        // 확인/취소는 선택 버리기 상태에서만 보이므로(런타임이 켬) 저장 상태는 비활성이다.
        private static void BuildDiscardButtons(RectTransform root, string popupId, Vector2 trashMin, Vector2 trashMax, Vector2 confirmMin, Vector2 confirmMax, Vector2 cancelMin, Vector2 cancelMax)
        {
            BuildBodyButton(root, "DiscardButton", "버림", InventoryPopupUIElementIds.DiscardButton(popupId), trashMin, trashMax);
            BuildBodyButton(root, "DiscardConfirmButton", "확인", InventoryPopupUIElementIds.DiscardConfirmButton(popupId), confirmMin, confirmMax).SetActive(false);
            BuildBodyButton(root, "DiscardCancelButton", "취소", InventoryPopupUIElementIds.DiscardCancelButton(popupId), cancelMin, cancelMax).SetActive(false);
        }

        private static GameObject BuildBodyButton(RectTransform root, string name, string text, string elementId, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = EditorUIBuilder.GetOrCreateUIObject(root, name);
            EditorUIBuilder.SetAnchors(go.GetComponent<RectTransform>(), anchorMin, anchorMax);
            EditorUIBuilder.EnsureImage(go, EditorUIColors.Button);
            EditorUIBuilder.EnsureButton(go);
            EditorUIBuilder.EnsureLabel(go.transform, text, autoSize: true, minFontSize: 10f, maxFontSize: 22f);
            EditorUIBuilder.EnsureMarker(go, elementId);
            return go;
        }

        // 버리기 경고(설계 102번 §5.1) - 본문 전체를 덮는 공용 확인 대화상자, 본문의 마지막 자식. 이름 목록이 길 수 있고 개인 물품 창(3×3)처럼
        // 본문이 작은 화면도 있어 패널을 공용 기본값(가운데 40%)보다 넓힌다.
        private static void BuildDiscardDialog(RectTransform root, string popupId)
        {
            EditorUIBuilder.BuildConfirmDialog(root, "DiscardDialog", InventoryPopupUIElementIds.DiscardDialog(popupId));
            var panel = root.Find("DiscardDialog/Panel");
            if (panel != null) EditorUIBuilder.SetAnchors((RectTransform)panel, new Vector2(0.06f, 0.15f), new Vector2(0.94f, 0.85f));
        }

        private static void BuildInfo(RectTransform root, string popupId, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions alignment)
        {
            var info = EditorUIBuilder.GetOrCreateUIObject(root, "Info");
            EditorUIBuilder.SetAnchors(info.GetComponent<RectTransform>(), anchorMin, anchorMax);
            var label = EditorUIBuilder.EnsureLabel(info.transform, string.Empty, autoSize: true, minFontSize: 10f, maxFontSize: 22f);
            label.alignment = alignment;
            EditorUIBuilder.EnsureMarker(label.gameObject, InventoryPopupUIElementIds.InfoLabel(popupId));
        }

        // 런타임이 복제해 재사용하는 원본. 비활성 상태로 두며 SceneUIRoot는 비활성 요소도 수집한다.
        private static void BuildTemplates(RectTransform root, string popupId)
        {
            var templates = EditorUIBuilder.GetOrCreateUIObject(root, "Templates");
            EditorUIBuilder.SetStretch(templates.GetComponent<RectTransform>());

            var item = EditorUIBuilder.GetOrCreateUIObject(templates.transform, "ItemTemplate");
            var background = EditorUIBuilder.EnsureImage(item, Color.white);
            var outline = EditorUIBuilder.GetOrAddComponent<Outline>(item);
            outline.effectColor = EditorUIColors.SelectionOutline;
            outline.effectDistance = new Vector2(3f, -3f);
            outline.enabled = false;
            var label = EditorUIBuilder.EnsureLabel(item.transform, string.Empty, autoSize: true, minFontSize: 8f, maxFontSize: 18f);
            // 선택 버리기 표시(설계 102번 §4.6) - 이름 위에 덮는 반투명 빨강, 입력은 아이템 배경이 받는다.
            var discardMark = EditorUIBuilder.GetOrCreateUIObject(item.transform, "DiscardMark");
            EditorUIBuilder.SetStretch(discardMark.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureImage(discardMark, DiscardMarkColor).raycastTarget = false;
            discardMark.transform.SetAsLastSibling();
            discardMark.SetActive(false);
            var view = EditorUIBuilder.GetOrAddComponent<InventoryItemView>(item);
            var so = new SerializedObject(view);
            so.FindProperty("background").objectReferenceValue = background;
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("selectionOutline").objectReferenceValue = outline;
            so.FindProperty("discardMark").objectReferenceValue = discardMark;
            so.ApplyModifiedProperties();
            EditorUIBuilder.EnsureMarker(item, InventoryPopupUIElementIds.ItemTemplate(popupId));
            item.SetActive(false);

            var cell = EditorUIBuilder.GetOrCreateUIObject(templates.transform, "CellTemplate");
            EditorUIBuilder.EnsureImage(cell, Color.white).raycastTarget = false;
            EditorUIBuilder.EnsureMarker(cell, InventoryPopupUIElementIds.CellTemplate(popupId));
            cell.SetActive(false);
        }
    }
}
