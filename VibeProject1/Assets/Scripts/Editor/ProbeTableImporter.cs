using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>Assets/Table/Probe/Probe.xlsx → ProbeTableAsset(설계 177 §2). 표 안의 검사를 통과해야 자산을 바꾼다.</summary>
    public static class ProbeTableImporter
    {
        public const string RelativePath = "Probe/Probe.xlsx";

        [MenuItem("Tools/Game/Table/Import Probe")]
        public static void Import()
        {
            var path = Path.Combine(Application.dataPath, "Table", RelativePath);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"{nameof(ProbeTableImporter)}: 워크북이 없어 건너뛴다 - '{path}'.");
                return;
            }

            var table = Read(path);
            var errors = ProbeTableValidator.CheckTable(table);
            if (errors.Count > 0) throw new FormatException("Probe.xlsx:\n" + string.Join("\n", errors));

            var asset = EditorTableReader.GetOrCreateAsset<ProbeTableAsset>(TableAssetPaths.ProbeTable);
            asset.Replace(table);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"{nameof(ProbeTableImporter)}: 임포트 완료(상대 {table.Contacts.Count}, 정탐 {table.Probes.Count}, 대사 {table.Statements.Count}, 반응 {table.Reactions.Count}, 규칙 {table.Rules.Count}).");
        }

        private static ProbeTable Read(string path)
        {
            var table = new ProbeTable();
            var conditions = EncounterConditionRegistry.CreateDefault();
            foreach (var row in EditorTableReader.ReadSheet(path, "Contact"))
            {
                var contact = new ProbeContactRow { PersonId = EditorTableReader.ParseRequiredString(row, "PersonId").Trim(), CityId = EditorTableReader.ParseInt(row, "CityId"), Conditions = EncounterConditionParser.Parse(Cell(row, "Conditions")) };
                foreach (var c in contact.Conditions)
                    if (!conditions.IsValidArgument(c.Key, c.Argument)) throw new FormatException($"Probe Contact '{contact.PersonId}': 조건 '{c.Key}:{c.Argument}'의 값 형식이 틀렸다.");
                table.Contacts.Add(contact);
            }
            foreach (var row in EditorTableReader.ReadSheet(path, "Probe"))
            {
                var probe = new ProbeRow { Id = Cell(row, "Id"), PersonId = Cell(row, "PersonId"), Topic = ParseName<ProbeTopic>(Cell(row, "Topic"), "Topic"), Keyword = Cell(row, "Keyword"), ExitNode = Cell(row, "ExitNode") };
                for (var i = 0; i < ProbeStats.Count; i++) probe.Stats[i] = EditorTableReader.ParseInt(row, ((ProbeStat)i).ToString());
                table.Probes.Add(probe);
            }
            foreach (var row in EditorTableReader.ReadSheet(path, "Stage"))
            {
                var stage = new ProbeStageRow { Id = Cell(row, "Id"), ProbeId = Cell(row, "ProbeId"), Order = EditorTableReader.ParseInt(row, "Order"), SummaryNode = Cell(row, "SummaryNode") };
                foreach (var part in Split(Cell(row, "BlockedActions"))) stage.BlockedActions.Add(ParseName<ProbeAction>(part, "BlockedActions"));
                table.Stages.Add(stage);
            }
            foreach (var row in EditorTableReader.ReadSheet(path, "Statement"))
                table.Statements.Add(new ProbeStatementRow { Id = Cell(row, "Id"), StageId = Cell(row, "StageId"), Order = EditorTableReader.ParseInt(row, "Order"), Node = Cell(row, "Node"), Hidden = OptionalBool(row, "Hidden") });
            foreach (var row in EditorTableReader.ReadSheet(path, "Reaction"))
            {
                var hasLower = Cell(row, "Lower").Length > 0;
                table.Reactions.Add(new ProbeReactionRow
                {
                    ProbeId = Cell(row, "ProbeId"), StageId = Cell(row, "StageId"), StatementId = Cell(row, "StatementId"), Action = ParseName<ProbeAction>(Cell(row, "Action"), "Action"), Offer = Cell(row, "Offer"),
                    MinAmount = Cell(row, "MinAmount").Length > 0 ? EditorTableReader.ParseInt(row, "MinAmount") : 0,
                    Node = Cell(row, "Node"), HasLower = hasLower, Lower = hasLower ? EditorTableReader.ParseInt(row, "Lower") : 0, Accept = OptionalBool(row, "Accept"),
                });
            }
            foreach (var row in EditorTableReader.ReadSheet(path, "Rule"))
                table.Rules.Add(new ProbeRuleRow { Id = Cell(row, "Id"), StageId = Cell(row, "StageId"), When = ParseWhen(Cell(row, "When")), Effect = ParseName<ProbeRuleEffect>(Cell(row, "Effect"), "Effect"), Target = Cell(row, "Target"), Node = Cell(row, "Node") });
            return table;
        }

        // `Will<=30;Greed<=50`
        private static List<ProbeThreshold> ParseWhen(string text)
        {
            var list = new List<ProbeThreshold>();
            foreach (var part in Split(text))
            {
                var at = part.IndexOf("<=", StringComparison.Ordinal);
                if (at < 0 || !int.TryParse(part.Substring(at + 2).Trim(), out var limit)) throw new FormatException($"Probe When '{part}'는 '수치<=숫자' 형식이어야 한다.");
                list.Add(new ProbeThreshold { Stat = ParseName<ProbeStat>(part.Substring(0, at).Trim(), "When"), AtMost = limit });
            }
            return list;
        }

        private static IEnumerable<string> Split(string text)
        {
            foreach (var part in text.Split(';')) if (part.Trim().Length > 0) yield return part.Trim();
        }

        private static bool OptionalBool(IReadOnlyDictionary<string, string> row, string column) => Cell(row, column).Length > 0 && EditorTableReader.ParseBool(row, column);

        private static T ParseName<T>(string text, string column) where T : struct, Enum
        {
            if (!Enum.TryParse<T>(text, out var value) || !Enum.IsDefined(typeof(T), value)) throw new FormatException($"Probe 컬럼 '{column}' 값 '{text}'은(는) {string.Join("/", Enum.GetNames(typeof(T)))} 중 하나여야 한다.");
            return value;
        }

        private static string Cell(IReadOnlyDictionary<string, string> row, string column) => row.TryGetValue(column, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : "";
    }
}
