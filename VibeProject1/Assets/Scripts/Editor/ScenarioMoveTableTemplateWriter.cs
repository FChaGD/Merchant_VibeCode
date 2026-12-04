using System.IO;
using ClosedXML.Excel;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// ScenarioMove.xlsx 템플릿(설계 138 §3). 첫 행의 도시 Id는 5단계(콘텐츠 적용)에서 확정한다 - 그 전에는 직접 도로로 이어진 기존 도시(1→3)를 자리 값으로 둔다.
    /// 이미 있으면 만들지 않는다(사용자 편집 보존).
    /// </summary>
    public static class ScenarioMoveTableTemplateWriter
    {
        [MenuItem("Tools/Game/Table/Create Scenario Move Template")]
        public static void CreateIfMissing()
        {
            var path = Path.Combine(Application.dataPath, "Table", ScenarioMoveTableImporter.RelativePath);
            if (File.Exists(path))
            {
                Debug.Log($"{nameof(ScenarioMoveTableTemplateWriter)}: 이미 있어 만들지 않는다 - '{path}'.");
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var workbook = new XLWorkbook();
            var moves = AddSheet(workbook, "ScenarioMove", "Id", "FromCityId", "ToCityId", "DurationSeconds", "AllowRandomEncounters", "FromIcon", "ToIcon", "Note");
            moves.Cell(2, 1).Value = 1;
            moves.Cell(2, 2).Value = 1;
            moves.Cell(2, 3).Value = 3;
            moves.Cell(2, 4).Value = 120;
            moves.Cell(2, 5).Value = "FALSE";
            moves.Cell(2, 6).Value = ScenarioMoveIconKeys.CurrentLocation;
            moves.Cell(2, 7).Value = ScenarioMoveIconKeys.Unknown;
            moves.Cell(2, 8).Value = "#1 첫 이동(깨어난 장소 → 첫 마을). 도시 Id는 5단계 확정 전 자리 값";

            var strings = AddSheet(workbook, "String", "Id", "FromName", "FromDescription", "ToName", "ToDescription");
            strings.Cell(2, 1).Value = 1;
            strings.Cell(2, 2).Value = "깨어난 장소";
            strings.Cell(2, 3).Value = "당신이 모든 것을 저버린 곳";
            strings.Cell(2, 4).Value = "이어진 길";
            strings.Cell(2, 5).Value = "도망과 진전, 모든 것을 안고 떠나갈 길";

            workbook.SaveAs(path);
            AssetDatabase.Refresh();
            Debug.Log($"{nameof(ScenarioMoveTableTemplateWriter)}: 템플릿 생성 - '{path}'.");
        }

        private static IXLWorksheet AddSheet(XLWorkbook workbook, string name, params string[] headers)
        {
            var sheet = workbook.Worksheets.Add(name);
            for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
            return sheet;
        }
    }
}
