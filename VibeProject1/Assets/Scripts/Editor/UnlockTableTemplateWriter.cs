using System.Collections.Generic;
using System.IO;
using ClosedXML.Excel;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// Unlock.xlsx가 없을 때 설계 137 §4.1의 해금 단위를 전부 채운 워크북을 만든다. 조건은 빈칸(미정) - 실제 조건은 콘텐츠 적용(5단계)에서 채운다.
    /// 이미 있으면 건드리지 않는다(기획자가 채운 내용을 덮어쓰지 않기 위해서다).
    /// </summary>
    public static class UnlockTableTemplateWriter
    {
        // 키 → (표시 이름, 예정 시점). 시설은 TownFacilityCatalog 이름을 쓴다.
        private static readonly Dictionary<string, (string Name, string Note)> Known = new()
        {
            [UnlockKeys.Departure] = ("정식 상행 준비", "#5"),
            [UnlockKeys.Formation] = ("정비창 버튼", "#5"),
            [UnlockKeys.Tactics] = ("방향성 지시 버튼", "아룻바사 이후"),
            [UnlockKeys.ManualTalk] = ("Field 대화 버튼", "#2"),
            [UnlockKeys.MovementGauge] = ("Field 이동 게이지 바", "#2 첫 이동부터 보임"),
            [UnlockKeys.CurrencyGold] = ("재화 HUD 디냘 칸", "돈을 쓸 필요가 생길 때(미정)"),
            [UnlockKeys.CurrencyWagonCount] = ("재화 HUD 마차 수 칸", "미정"),
            [UnlockKeys.CurrencyUnitCount] = ("재화 HUD 유닛 수 칸", "미정"),
            [UnlockKeys.CurrencyReputation] = ("재화 HUD 평판 칸", "미정"),
            [UnlockKeys.Date] = ("날짜 HUD", "미정"),
            [UnlockKeys.InventoryTradeGoods] = ("상단 물류품 바로가기", "#5"),
            [UnlockKeys.InventoryEquipment] = ("장비 바로가기", "아룻바사 이후"),
            [UnlockKeys.InventoryConsumable] = ("소모품 바로가기", "아룻바사 이후"),
            [UnlockKeys.InventoryPersonalItem] = ("개인 물품 바로가기", "아룻바사 이후"),
            [UnlockKeys.MenuInfoTab] = ("메뉴 정보 탭", "#2(135 44행)"),
            [UnlockKeys.MenuKnowledgeTab] = ("메뉴 지식 탭", "#2(이동 3%)"),
        };

        private static readonly Dictionary<string, string> FacilityNotes = new()
        {
            [TownFacilityIds.Inn] = "#3",
            [TownFacilityIds.Tavern] = "#4",
            [TownFacilityIds.Stable] = "#5",
            [TownFacilityIds.TradeGoodsMarket] = "#5",
            [TownFacilityIds.MercenaryContact] = "#5",
            [TownFacilityIds.GeneralStore] = "#6",
            [TownFacilityIds.MerchantGuild] = "아룻바사 이후",
            [TownFacilityIds.Pawnshop] = "아룻바사 이후",
            [TownFacilityIds.Blacksmith] = "아룻바사 이후",
        };

        [MenuItem("Tools/Game/Table/Create Unlock Template")]
        public static void CreateIfMissing()
        {
            var path = Path.Combine(Application.dataPath, "Table", UnlockTableImporter.RelativePath);
            if (File.Exists(path))
            {
                Debug.Log($"{nameof(UnlockTableTemplateWriter)}: 이미 있어 만들지 않는다 - '{path}'.");
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var workbook = new XLWorkbook();
            var unlock = AddSheet(workbook, "Unlock", "Id", "Key", "Panel", "Condition", "Note", "Highlight");
            var strings = AddSheet(workbook, "String", "Id", "Name", "Description");
            var id = 1;
            foreach (var key in UnlockKeys.All)
            {
                var (name, note) = Describe(key);
                var r = id + 1;
                unlock.Cell(r, 1).Value = id;
                unlock.Cell(r, 2).Value = key;
                unlock.Cell(r, 3).Value = PanelOf(key);
                unlock.Cell(r, 5).Value = note;
                strings.Cell(r, 1).Value = id;
                strings.Cell(r, 2).Value = name;
                id++;
            }
            workbook.SaveAs(path);
            AssetDatabase.Refresh();
            Debug.Log($"{nameof(UnlockTableTemplateWriter)}: 템플릿 생성({id - 1}행) - '{path}'.");
        }

        private static (string Name, string Note) Describe(string key)
        {
            if (Known.TryGetValue(key, out var known)) return known;
            foreach (var facilityId in TownFacilityCatalog.AllFacilityIds)
            {
                if (UnlockKeys.Facility(facilityId) != key) continue;
                return (TownFacilityCatalog.GetFacilityLabel(facilityId) + " 시설", FacilityNotes.TryGetValue(facilityId, out var note) ? note : "미정");
            }
            return (key, "미정");
        }

        private static string PanelOf(string key)
        {
            foreach (var panel in new[] { UnlockKeys.PanelCurrency, UnlockKeys.PanelInventoryShortcuts })
            {
                foreach (var member in UnlockKeys.KeysOfPanel(panel))
                {
                    if (member == key) return panel;
                }
            }
            return "";
        }

        private static IXLWorksheet AddSheet(XLWorkbook workbook, string name, params string[] headers)
        {
            var sheet = workbook.Worksheets.Add(name);
            for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
            return sheet;
        }
    }
}
