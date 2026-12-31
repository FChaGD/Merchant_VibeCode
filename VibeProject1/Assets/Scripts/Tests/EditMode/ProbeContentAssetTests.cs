using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>실제 정탐 콘텐츠(ProbeTable 자산 + 대본) 정합성(설계 177 §2.5).</summary>
    public class ProbeContentAssetTests
    {
        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"'{path}' 자산이 없다 - Tools > Game > Table > Import All.");
            return asset;
        }

        [Test]
        public void TableAndScripts_AreValid()
        {
            var table = Load<ProbeTableAsset>(TableAssetPaths.ProbeTable).Table;
            var encounter = Load<EncounterTableAsset>(TableAssetPaths.EncounterTable);
            var stats = Load<CharacterStatsTableAsset>(TableAssetPaths.CharacterStatsTable);
            var cities = Load<TripCityMapAsset>(TableAssetPaths.TripCityMap);
            var wagons = Load<CaravanAssetTableAsset>(TableAssetPaths.WagonTable);
            var goods = Load<ItemDefinitionTableAsset>(TableAssetPaths.TradeGoodsItemTable);
            var personal = Load<ItemDefinitionTableAsset>(TableAssetPaths.PersonalItemItemTable);
            var offerable = new[] { goods, personal, Load<ItemDefinitionTableAsset>(TableAssetPaths.EquipmentItemTable), Load<ItemDefinitionTableAsset>(TableAssetPaths.ConsumableItemTable) };
            var nodes = Directory.GetFiles(Path.Combine(Application.dataPath, "Content/Dialogue"), "*.yarn", SearchOption.AllDirectories)
                .SelectMany(f => YarnSourceScanner.Scan(File.ReadAllText(f))).ToList();
            bool Person(string id) => encounter.People.Any(p => p.Id == id) || stats.TryGetEntry(id, out _);

            var errors = ProbeTableValidator.CheckTable(table);
            errors.AddRange(ProbeTableValidator.CheckContent(table, nodes, new ProbeContentRules
            {
                PersonExists = Person,
                KeywordExists = id => encounter.Keywords.Any(k => k.Id == id),
                ItemExists = id => offerable.Any(t => t.TryGetEntry(id, out _)),
                CityExists = id => cities.Cities.Any(c => c.CityId == id),
                Script = new EventScriptRules
                {
                    ItemExists = id => goods.TryGetEntry(id, out _) || personal.TryGetEntry(id, out _),
                    WagonKindExists = id => wagons.Entries.Any(w => w.Id == id),
                    CharacterExists = id => stats.TryGetEntry(id, out _),
                    SpeakerExists = Person,
                },
            }));
            // 정탐 시점의 미니 대사는 표가 달라 임포터가 확인하지 못한다.
            foreach (var talk in encounter.MiniTalks)
                if (MiniTalkMoments.TryGetProbeId(talk.Moment, out var probeId) && !table.Probes.Exists(p => p.Id == probeId)) errors.Add($"MiniTalk '{talk.Id}': 정탐 '{probeId}'가 없다.");
            CollectionAssert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
