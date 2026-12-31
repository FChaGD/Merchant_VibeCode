using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// Assets/Table/Unlock/Unlock.xlsx → UnlockTableAsset(설계 137 §5). Unlock·String 시트를 Id로 합치고 검사(UnlockTableValidator)를 통과해야 자산을 바꾼다 -
    /// 코드 키와 어긋난 테이블이 들어가면 화면이 조용히 잠긴 채 남기 때문이다. 워크북이 없으면 경고만 남기고 중단한다(Quest 임포터와 같은 방식).
    /// </summary>
    public static class UnlockTableImporter
    {
        public const string RelativePath = "Unlock/Unlock.xlsx";

        [MenuItem("Tools/Game/Table/Import Unlock")]
        public static void Import()
        {
            var path = Path.Combine(Application.dataPath, "Table", RelativePath);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"{nameof(UnlockTableImporter)}: 워크북이 없어 건너뛴다 - '{path}'(Tools > Game > Table > Create Unlock Template).");
                return;
            }

            var rows = ReadRows(path);
            UnlockTableValidator.Validate(rows);

            var asset = EditorTableReader.GetOrCreateAsset<UnlockTableAsset>(TableAssetPaths.UnlockTable);
            asset.ReplaceAll(rows);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"{nameof(UnlockTableImporter)}: 임포트 완료({rows.Count}건).");
        }

        private static List<UnlockRow> ReadRows(string path)
        {
            var rows = new List<UnlockRow>();
            var byId = new Dictionary<int, UnlockRow>();
            foreach (var row in EditorTableReader.ReadSheet(path, "Unlock"))
            {
                var r = new UnlockRow
                {
                    Id = EditorTableReader.ParseInt(row, "Id"),
                    Key = Cell(row, "Key"),
                    Panel = Cell(row, "Panel"),
                    Condition = Cell(row, "Condition"),
                    Note = Cell(row, "Note"),
                    Highlight = UnlockTableValidator.ParseHighlight(Cell(row, "Highlight"), EditorTableReader.ParseInt(row, "Id")),
                };
                rows.Add(r);
                byId.TryAdd(r.Id, r); // Id 중복은 검사기가 오류로 낸다.
            }

            foreach (var row in EditorTableReader.ReadSheet(path, "String"))
            {
                var idText = Cell(row, "Id");
                if (!int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) || !byId.TryGetValue(id, out var target))
                {
                    throw new System.FormatException($"Unlock String 시트: Id '{idText}'가 Unlock 시트에 없다.");
                }
                target.Name = Cell(row, "Name");
                target.Description = Cell(row, "Description");
            }
            return rows;
        }

        private static string Cell(IReadOnlyDictionary<string, string> row, string column) =>
            row.TryGetValue(column, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : "";
    }
}
