using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// Hub의 시설 화면·상행 준비·골드 환전·인벤토리 팝업에 기존 UI 아트를 입힌다(기획 131, 설계 132). HubArtSkinBuilder 끝에서 돈다 -
    /// 구조 빌더 10곳을 고치지 않고 빌드가 끝난 뒤 단색 배경을 덮어쓰는 기존 방식(기획 117·118)과 같다.
    /// 화면 단위 패널·확인 창 = 큰 패널, 안쪽 구역 = 작은 패널(기획 118 선례). 버튼·목록 행은 화면 단위 일괄(디버그 버튼 제외).
    /// 툴팁·어둡게 깔기·뷰포트·아이템 템플릿·색 견본·행 유닛 아이콘은 건드리지 않는다. 경로는 각 빌더의 오브젝트 이름(get-or-create 기준)과 같다.
    /// </summary>
    internal static class TownScreenArtSkin
    {
        // 화면 루트 마커 아래 경로 표 - 마을 UI 완성 전 하드코딩 방침(직접 나열).
        private sealed class ScreenSpec
        {
            public string RootId;
            public string[] LargePanels = System.Array.Empty<string>();
            public string[] SmallPanels = System.Array.Empty<string>();
            public string[] Cells = System.Array.Empty<string>();
        }

        public static void Apply(SceneUIRoot sceneUIRoot)
        {
            var buttons = 0;
            foreach (var spec in Specs())
            {
                var root = Find(sceneUIRoot, spec.RootId);
                if (root == null) continue;
                foreach (var path in spec.LargePanels) SharedPanelArtSkin.LargePanel(root, path);
                foreach (var path in spec.SmallPanels) SharedPanelArtSkin.SmallPanel(root, path);
                foreach (var path in spec.Cells) Cell(root, path);
                buttons += UIArtSkin.ApplyButtonFramesUnder(root, IsDebugButton);
            }

            ApplyInn(sceneUIRoot, ref buttons);
            ApplyInventoryPopups(sceneUIRoot, ref buttons);
            ApplyTripDropdown(sceneUIRoot);
            ApplyTripMapBackground(sceneUIRoot);
            ApplyRestGauge(sceneUIRoot);

            Debug.Log($"마을 화면 아트 적용(기획 131): 글자 버튼·목록 행 {buttons}개에 버튼 프레임 적용.");
        }

        private static IEnumerable<ScreenSpec> Specs()
        {
            yield return new ScreenSpec
            {
                RootId = TradeGoodsMarketUIElementIds.Root,
                LargePanels = new[] { "ShopPanel", "InventoryPanel", "InventoryPanel/DiscardDialog/Panel" },
                SmallPanels = new[] { "ShopPanel/Header", "ShopPanel/StockList", "InventoryPanel/Header", "InventoryPanel/StagingArea" },
                Cells = new[] { "InventoryPanel/Templates/CellTemplate", "ShopPanel/ItemInfo/Preview/CellTemplate" },
            };
            yield return new ScreenSpec
            {
                RootId = RosterShopUIElementIds.Of(RosterShopUIElementIds.MercenaryContactPrefix, RosterShopUIElementIds.Root),
                LargePanels = new[] { "CandidatePanel", "OwnedPanel" },
                SmallPanels = new[] { "CandidatePanel/Header", "CandidatePanel/CandidateList", "OwnedPanel/Header" },
            };
            yield return new ScreenSpec
            {
                RootId = RosterShopUIElementIds.Of(RosterShopUIElementIds.StablePrefix, RosterShopUIElementIds.Root),
                LargePanels = new[] { "CandidatePanel", "OwnedPanel", "SaleConfirmDialog/Panel" },
                SmallPanels = new[] { "CandidatePanel/Header", "CandidatePanel/CandidateList", "OwnedPanel/Header", "OwnedPanel/OwnedListRoot/List" },
            };
            yield return new ScreenSpec
            {
                RootId = InnUIElementIds.ProgressRoot,
                LargePanels = new[] { "Panel" },
                SmallPanels = new[] { "Panel/EventArea", "Panel/RecoveryArea" },
            };
            yield return new ScreenSpec
            {
                RootId = MerchantGuildUIElementIds.Root,
                LargePanels = new[] { "ListPanel", "DetailPanel", "ConfirmDialog/Panel" },
                SmallPanels = new[] { "ListPanel/Header", "ListPanel/List", "DetailPanel/Header" },
            };
            yield return new ScreenSpec
            {
                RootId = TavernUIElementIds.Root,
                LargePanels = new[] { "Menu/ContactPanel", "Menu/KeywordPanel", "Offer/Panel" },
                SmallPanels = new[] { "Menu/ContactPanel/Header", "Menu/ContactPanel/List", "Menu/KeywordPanel/Header", "Menu/KeywordPanel/List", "Offer/Panel/Header", "Offer/Panel/Items" },
            };
            yield return new ScreenSpec
            {
                RootId = TripUIElementIds.PanelRoot,
                LargePanels = new[] { "DepartureConfirmDialog/Panel" },
                SmallPanels = new[] { "Map", "OriginInfo", "DestinationInfo", "Summary" },
            };
            yield return new ScreenSpec
            {
                RootId = GoldConversionUIElementIds.Root,
                LargePanels = new[] { "Panel" },
            };
        }

        // 숙소 - 휴식 패널 + 인벤토리 탭 본문. 탭 본문은 오브젝트 이름이 아니라 편집 본문 루트 마커(숙소 접두)로 찾는다 - 이름 규칙을
        // 구조 빌더와 따로 적어 두면 한쪽만 바뀔 때 테두리가 경고 없이 빠진다.
        private static void ApplyInn(SceneUIRoot sceneUIRoot, ref int buttons)
        {
            var root = Find(sceneUIRoot, InnUIElementIds.Root);
            if (root == null) return;
            SharedPanelArtSkin.LargePanel(root, "RestPanel");
            SharedPanelArtSkin.SmallPanel(root, "RestPanel/Header");
            SharedPanelArtSkin.LargePanel(root, "TabPanel");
            foreach (var spec in InventoryPopupSpecs.InnTabs)
            {
                var body = Find(sceneUIRoot, InventoryPopupUIElementIds.Root(InnUIElementIds.BodyPrefix(spec.PopupId)));
                if (body == null) continue;
                SharedPanelArtSkin.SmallPanel(body.parent, body.name);
                SharedPanelArtSkin.LargePanel(body, "DiscardDialog/Panel");
                Cell(body, "Templates/CellTemplate");
            }
            buttons += UIArtSkin.ApplyButtonFramesUnder(root, IsDebugButton);
        }

        // 인벤토리 팝업 4종 - 본체가 루트 마커 자신이라 경로 대신 Image로 적용.
        private static void ApplyInventoryPopups(SceneUIRoot sceneUIRoot, ref int buttons)
        {
            foreach (var spec in InventoryPopupSpecs.All)
            {
                var root = Find(sceneUIRoot, InventoryPopupUIElementIds.Root(spec.PopupId));
                if (root == null) continue;
                SharedPanelArtSkin.LargePanel(root.GetComponent<Image>());
                SharedPanelArtSkin.SmallPanel(root, "TitleBar");
                if (root.Find("StagingArea") != null) SharedPanelArtSkin.SmallPanel(root, "StagingArea");
                SharedPanelArtSkin.LargePanel(root, "DiscardDialog/Panel");
                Cell(root, "Templates/CellTemplate");
                buttons += UIArtSkin.ApplyButtonFramesUnder(root, IsDebugButton);
            }
        }

        private static void ApplyTripDropdown(SceneUIRoot sceneUIRoot)
        {
            var dropdown = Find(sceneUIRoot, TripUIElementIds.RegionDropdown);
            if (dropdown != null) SharedPanelArtSkin.ApplyDropdown(dropdown.GetComponent<TMP_Dropdown>());
        }

        // 상행 지도 바탕(설계 134 §5.3) - 지도 내용 영역(2400px)을 양피지 그림으로 반복해 채운다. 한 장이 화면에서 이 크기가 되도록 배율을 맞춘다.
        private const float MapParchmentTileSize = 512f;

        private static void ApplyTripMapBackground(SceneUIRoot sceneUIRoot)
        {
            var map = Find(sceneUIRoot, TripUIElementIds.MapRoot);
            var content = map != null ? map.Find("Viewport/Content")?.GetComponent<Image>() : null;
            var sprite = UIArtAssets.LoadTexture(UIArtAssets.MapParchment);
            if (content == null || sprite == null)
            {
                if (map != null) Debug.LogWarning("마을 화면 아트 적용: 상행 지도 Viewport/Content Image를 찾을 수 없다.");
                return;
            }

            content.sprite = sprite;
            content.type = Image.Type.Tiled;
            content.color = Color.white;
            content.pixelsPerUnitMultiplier = UIArtSkin.TiledMultiplier(sprite, sprite.rect.width, MapParchmentTileSize);
        }

        private static void ApplyRestGauge(SceneUIRoot sceneUIRoot)
        {
            var root = Find(sceneUIRoot, InnUIElementIds.ProgressRoot);
            var gauge = root != null ? root.Find("Panel/Gauge") : null;
            if (gauge == null) { Debug.LogWarning("마을 화면 아트 적용: 숙소 휴식 진행 게이지를 찾을 수 없다."); return; }
            var fillArea = gauge.Find("FillArea") as RectTransform;
            var fill = fillArea != null ? fillArea.Find("Fill") : null;
            UIArtSkin.ApplyAnchoredGauge(gauge.GetComponent<Image>(), fillArea, fill != null ? fill.GetComponent<Image>() : null);
        }

        private static void Cell(Transform root, string path)
        {
            var cell = root.Find(path);
            if (cell == null) { Debug.LogWarning($"마을 화면 아트 적용: '{root.name}/{path}'를 찾을 수 없다."); return; }
            UIArtSkin.ApplyCellFrame(cell.GetComponent<Image>());
        }

        // 디버그 전용 버튼(상행 지도 편집 등)은 범위 밖(기획 131 §2) - 자신이나 상위 오브젝트 이름이 Debug로 시작하면 디버그 UI다(확인 패널 안 버튼 포함).
        private static bool IsDebugButton(Button button)
        {
            for (var t = button.transform; t != null; t = t.parent)
                if (t.name.StartsWith("Debug")) return true;
            return false;
        }

        private static Transform Find(SceneUIRoot sceneUIRoot, string id)
        {
            var marker = EditorUIBuilder.FindMarker(sceneUIRoot, id);
            if (marker == null) Debug.LogWarning($"마을 화면 아트 적용: '{id}' 요소를 찾을 수 없다.");
            return marker != null ? marker.transform : null;
        }
    }
}
