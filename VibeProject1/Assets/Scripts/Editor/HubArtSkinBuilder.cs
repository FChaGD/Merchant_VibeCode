using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// Hub에 AI 생성 아트(기획 117번 §5)를 입힌다 - 구조를 만드는 빌더(HudUIBuilder 등)가 모두 끝난 뒤 마지막에 돌아
    /// 그들이 넣은 단색 배경·흰 글자를 덮어쓴다. 아트 적용을 한곳에 모은 이유: 적용 범위를 다른 화면으로 넓히거나 되돌릴 때
    /// 구조 빌더 15곳을 건드리지 않게 하기 위함(마을 UI 완성 전 하드코딩 방침 - 대상은 마커 Id 목록으로 직접 나열).
    /// </summary>
    internal static class HubArtSkinBuilder
    {
        public static void Apply(SceneUIRoot sceneUIRoot)
        {
            // 기호 아이콘(설계 134 §4)은 맨 앞 - 아래 버튼 일괄 프레임 적용이 아이콘 버튼을 건너뛰게 하려면 먼저 바꿔 둬야 한다.
            SymbolIconArtSkin.Apply(sceneUIRoot);

            foreach (var id in PanelIds()) UIArtSkin.ApplyPanelFrame(FindImage(sceneUIRoot, id));

            // 툴팁(CapacityTooltip)은 공용 툴팁 모양(검은 바탕·흰 글자)을 유지한다(기획 117번 §5).
            var tooltip = EditorUIBuilder.FindMarker(sceneUIRoot, HubUIElementIds.CurrencyCapacityTooltip);
            ApplyPanelText(sceneUIRoot, HubUIElementIds.CurrencyPanelRoot, tooltip != null ? tooltip.transform : null);
            ApplyPanelText(sceneUIRoot, HubUIElementIds.DatePanelRoot, null);

            foreach (var id in SingleLineButtonIds()) UIArtSkin.ApplyButtonFrame(FindImage(sceneUIRoot, id), singleLine: true);

            // Field와 같은 빌더로 만드는 공용 패널(정비창·방향성 지시·화물 회수·이벤트 대화/선택) - Field와 모양을 맞춘다(사용자 결정 2026-11-23).
            foreach (var id in SharedPanelRootIds())
            {
                var root = EditorUIBuilder.FindMarker(sceneUIRoot, id);
                if (root == null) Debug.LogWarning($"Hub 아트 적용: '{id}' 요소를 찾을 수 없다.");
                else UIArtSkin.ApplyButtonFramesUnder(root.transform);
            }

            // 공용 패널의 바탕·말풍선·드롭다운 등(기획 118번) - Field와 같은 모양.
            SharedPanelArtSkin.Apply(sceneUIRoot);

            UIArtSkin.ApplyIcon(FindImage(sceneUIRoot, HubUIElementIds.CurrencyIcon), UIArtAssets.GoldIcon);
            UIArtSkin.ApplyIcon(FindImage(sceneUIRoot, HubUIElementIds.CurrencyWagonIcon), UIArtAssets.WagonIcon);
            UIArtSkin.ApplyIcon(FindImage(sceneUIRoot, HubUIElementIds.CurrencyUnitIcon), UIArtAssets.MercenaryFacilityIcon);
            UIArtSkin.ApplyIcon(FindImage(sceneUIRoot, HubUIElementIds.CurrencyReputationIcon), UIArtAssets.ReputationIcon);

            // 시설 화면·상행 준비·골드 환전·인벤토리 팝업(기획 131).
            TownScreenArtSkin.Apply(sceneUIRoot);
        }

        private static IEnumerable<string> PanelIds()
        {
            yield return HubUIElementIds.CurrencyPanelRoot;
            yield return HubUIElementIds.DatePanelRoot;
        }

        // 좁은 상시 버튼 - 안쪽 여백 때문에 두 줄로 꺾이지 않게 한 줄 고정.
        private static IEnumerable<string> SingleLineButtonIds()
        {
            yield return HubUIElementIds.DepartureButton;
            yield return HubUIElementIds.FormationButton;
            yield return HubUIElementIds.TacticsButton;
            foreach (var categoryId in TownFacilityCatalog.CategoryIds) yield return HubUIElementIds.TownCategoryButton(categoryId);
            foreach (var spec in InventoryPopupSpecs.All) yield return HubUIElementIds.InventoryShortcutButton(spec.PopupId);
            // 카테고리 진입 후 시설 버튼·뒤로 가기(사용자 지시 2026-11-23).
            foreach (var facilityId in TownFacilityCatalog.AllFacilityIds) yield return TownUIElementIds.FacilityButton(facilityId);
            yield return TownUIElementIds.BackButton;
        }

        private static IEnumerable<string> SharedPanelRootIds()
        {
            yield return FormationUIElementIds.PanelRoot;
            yield return TacticsUIElementIds.PanelRoot;
            yield return FieldCargoRecoveryUIElementIds.Root;
            yield return FieldEventUIElementIds.DialogueRoot;
            yield return FieldEventUIElementIds.ChoiceRoot;
        }

        private static void ApplyPanelText(SceneUIRoot sceneUIRoot, string id, Transform skipUnder)
        {
            var marker = EditorUIBuilder.FindMarker(sceneUIRoot, id);
            if (marker == null) return;
            foreach (var text in marker.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                if (skipUnder != null && text.transform.IsChildOf(skipUnder)) continue;
                text.color = UIArtAssets.TextOnParchment;
            }
        }

        private static Image FindImage(SceneUIRoot sceneUIRoot, string id)
        {
            var marker = EditorUIBuilder.FindMarker(sceneUIRoot, id);
            if (marker == null) Debug.LogWarning($"Hub 아트 적용: '{id}' 요소를 찾을 수 없다.");
            return marker != null ? marker.GetComponent<Image>() : null;
        }
    }
}
