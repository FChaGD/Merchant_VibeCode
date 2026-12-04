using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// Assets/Table/Scenario/ScenarioMove.xlsx → ScenarioMoveTableAsset(설계 138 §3). ScenarioMove·String 시트를 Id로 합치고 검사를 통과해야 자산을 바꾼다.
    /// 도시·도로 검사는 City 원본 엑셀을 직접 읽는다 - 임포트 순서와 무관하게 같은 결과를 내기 위해서다(Quest 임포터와 같은 방식).
    /// </summary>
    public static class ScenarioMoveTableImporter
    {
        public const string RelativePath = "Scenario/ScenarioMove.xlsx";
        private const string CityRelativePath = "City/City.xlsx";

        [MenuItem("Tools/Game/Table/Import Scenario Move")]
        public static void Import()
        {
            var path = TablePath(RelativePath);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"{nameof(ScenarioMoveTableImporter)}: 워크북이 없어 건너뛴다 - '{path}'(Tools > Game > Table > Create Scenario Move Template).");
                return;
            }

            var rows = ReadRows(path);
            var (cities, roads) = ReadCityReferences();
            ScenarioMoveTableValidator.Validate(rows, cities, roads);

            var asset = EditorTableReader.GetOrCreateAsset<ScenarioMoveTableAsset>(TableAssetPaths.ScenarioMoveTable);
            asset.ReplaceAll(rows);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"{nameof(ScenarioMoveTableImporter)}: 임포트 완료({rows.Count}건).");
        }

        private static string TablePath(string relative) => Path.Combine(Application.dataPath, "Table", relative);

        private static List<ScenarioMoveRow> ReadRows(string path)
        {
            var rows = new List<ScenarioMoveRow>();
            var byId = new Dictionary<int, ScenarioMoveRow>();
            foreach (var row in EditorTableReader.ReadSheet(path, "ScenarioMove"))
            {
                var id = EditorTableReader.ParseInt(row, "Id");
                var duration = Cell(row, "DurationSeconds");
                var r = new ScenarioMoveRow
                {
                    Id = id,
                    FromCityId = EditorTableReader.ParseInt(row, "FromCityId"),
                    ToCityId = EditorTableReader.ParseInt(row, "ToCityId"),
                    DurationSeconds = duration == "" ? 0f : float.Parse(duration, CultureInfo.InvariantCulture),
                    AllowRandomEncounters = ParseBool(Cell(row, "AllowRandomEncounters"), id),
                    FromIcon = Cell(row, "FromIcon"),
                    ToIcon = Cell(row, "ToIcon"),
                    Note = Cell(row, "Note"),
                };
                rows.Add(r);
                byId.TryAdd(r.Id, r); // Id 중복은 검사기가 오류로 낸다.
            }

            foreach (var row in EditorTableReader.ReadSheet(path, "String"))
            {
                var idText = Cell(row, "Id");
                if (!int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) || !byId.TryGetValue(id, out var target))
                {
                    throw new System.FormatException($"ScenarioMove String 시트: Id '{idText}'가 ScenarioMove 시트에 없다.");
                }
                target.FromName = Cell(row, "FromName");
                target.FromDescription = Cell(row, "FromDescription");
                target.ToName = Cell(row, "ToName");
                target.ToDescription = Cell(row, "ToDescription");
            }
            return rows;
        }

        // 도로 끝점은 "C<도시 Id>"(관문은 "G…") - 도시끼리 직접 이은 도로만 모은다.
        private static (HashSet<int> cities, HashSet<(int, int)> roads) ReadCityReferences()
        {
            var path = TablePath(CityRelativePath);
            var cities = new HashSet<int>();
            foreach (var row in EditorTableReader.ReadSheet(path, "CityData")) cities.Add(EditorTableReader.ParseInt(row, "Id"));
            var roads = new HashSet<(int, int)>();
            foreach (var row in EditorTableReader.ReadSheet(path, "RoadData"))
            {
                if (TryCity(Cell(row, "NodeA"), out var a) && TryCity(Cell(row, "NodeB"), out var b)) roads.Add((a, b));
            }
            return (cities, roads);
        }

        private static bool TryCity(string node, out int cityId)
        {
            cityId = 0;
            return node.Length > 1 && node[0] == 'C' && int.TryParse(node.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out cityId);
        }

        private static bool ParseBool(string text, int id) => text.ToUpperInvariant() switch
        {
            "TRUE" or "1" => true,
            "FALSE" or "0" or "" => false,
            _ => throw new System.FormatException($"ScenarioMove Id {id}: AllowRandomEncounters '{text}'는 TRUE/FALSE여야 한다."),
        };

        private static string Cell(IReadOnlyDictionary<string, string> row, string column) =>
            row.TryGetValue(column, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : "";
    }
}
