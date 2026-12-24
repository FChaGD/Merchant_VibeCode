using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// Assets/Table/Journal/Journal.xlsx → JournalTableAsset(설계 159 §4). 문장은 String 시트에서 Id로 합치고, 검사를 통과해야 자산을 바꾼다.
    /// </summary>
    public static class JournalTableImporter
    {
        public const string RelativePath = "Journal/Journal.xlsx";

        [MenuItem("Tools/Game/Table/Import Journal")]
        public static void Import()
        {
            var path = Path.Combine(Application.dataPath, "Table", RelativePath);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"{nameof(JournalTableImporter)}: 워크북이 없어 건너뛴다 - '{path}'.");
                return;
            }

            var table = Read(path);
            JournalTableValidator.Validate(table);

            var asset = EditorTableReader.GetOrCreateAsset<JournalTableAsset>(TableAssetPaths.JournalTable);
            asset.Replace(table);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"{nameof(JournalTableImporter)}: 임포트 완료(항목 {table.Entries.Count}건, 줄 {table.Lines.Count}건).");
        }

        private static JournalTable Read(string path)
        {
            var texts = new Dictionary<string, string>();
            foreach (var row in EditorTableReader.ReadSheet(path, "String"))
            {
                if (!texts.TryAdd(Cell(row, "Id"), Cell(row, "Text"))) throw new FormatException($"Journal String 시트: Id '{Cell(row, "Id")}'가 중복됐다.");
            }

            var used = new HashSet<string>();
            string TextOf(string id)
            {
                used.Add(id);
                return texts.TryGetValue(id, out var text) ? text : "";
            }

            var table = new JournalTable();
            foreach (var row in EditorTableReader.ReadSheet(path, "Category"))
            {
                var id = Cell(row, "Id");
                table.Categories.Add(new JournalCategoryRow { Id = id, Tab = ParseName<JournalTab>(row, "Tab"), Order = EditorTableReader.ParseInt(row, "Order"), Name = TextOf(id) });
            }
            foreach (var row in EditorTableReader.ReadSheet(path, "Entry"))
            {
                table.Entries.Add(new JournalEntryRow { Id = Cell(row, "Id"), Category = Cell(row, "Category"), Order = EditorTableReader.ParseInt(row, "Order") });
            }
            foreach (var row in EditorTableReader.ReadSheet(path, "Line"))
            {
                var id = Cell(row, "Id");
                table.Lines.Add(new JournalLineRow
                {
                    Id = id,
                    Entry = Cell(row, "Entry"),
                    Kind = ParseName<JournalLineKind>(row, "Kind"),
                    Order = EditorTableReader.ParseInt(row, "Order"),
                    Condition = Cell(row, "Condition"),
                    Text = TextOf(id),
                });
            }

            foreach (var id in texts.Keys)
            {
                if (!used.Contains(id)) throw new FormatException($"Journal String 시트: Id '{id}'를 쓰는 분류·줄이 없다.");
            }
            return table;
        }

        private static T ParseName<T>(IReadOnlyDictionary<string, string> row, string column) where T : struct, Enum
        {
            var text = Cell(row, column);
            if (!Enum.TryParse<T>(text, out var value) || !Enum.IsDefined(typeof(T), value))
            {
                throw new FormatException($"Journal 컬럼 '{column}' 값 '{text}'은(는) {string.Join("/", Enum.GetNames(typeof(T)))} 중 하나여야 한다.");
            }
            return value;
        }

        private static string Cell(IReadOnlyDictionary<string, string> row, string column) =>
            row.TryGetValue(column, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : "";
    }
}
