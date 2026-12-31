using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>발단 #3 첫날 밤까지의 콘텐츠(기획 148, 설계 149 §7) - 실제 테이블 자산과 Village.yarn으로 발생 순서·해금 조건·치환 문장을 확인한다.</summary>
    public class VillageContentTests
    {
        private EncounterTableAsset table;
        private EncounterHistory history;

        [SetUp]
        public void SetUp()
        {
            table = AssetDatabase.LoadAssetAtPath<EncounterTableAsset>(TableAssetPaths.EncounterTable);
            Assert.IsNotNull(table, "EncounterTable 자산이 없다 - Tools > Game > Table > Import Encounter.");
            history = new EncounterHistory();
        }

        // 체류 도시 값은 일부러 시험용 휴식 이벤트(town:4)가 성립하는 도시로 둔다 - 그때도 본편 이벤트가 먼저여야 한다.
        private string Pick(EventPlace place, string moment = "")
        {
            var entries = table.Events.Where(e => e.Place == place && e.Moment == moment).ToList();
            var context = EncounterConditionContextFactory.CreateForTown(default, 4, _ => 0, history);
            return RestEventSelector.PickFixed(entries, history, EncounterConditionRegistry.CreateDefault(), context)?.Id;
        }

        [Test]
        public void Events_FollowEachOther()
        {
            var inn = TownEventMoments.Facility(TownFacilityIds.Inn);
            Assert.IsNull(Pick(EventPlace.Town, TownEventMoments.Enter), "검문 전에는 마을 진입 이벤트가 없다");
            history.RecordCompleted("S1_Checkpoint");
            Assert.AreEqual("S3_VillageEnter", Pick(EventPlace.Town, TownEventMoments.Enter));
            Assert.IsNull(Pick(EventPlace.Town, inn));
            history.RecordCompleted("S3_VillageEnter");
            Assert.IsNull(Pick(EventPlace.Town, TownEventMoments.Enter));
            Assert.AreEqual("S3_InnBargain", Pick(EventPlace.Town, inn));
            Assert.AreNotEqual("S3_NightResolve", Pick(EventPlace.Rest));
            history.RecordCompleted("S3_InnBargain");
            Assert.IsNull(Pick(EventPlace.Town, TownEventMoments.AfterRest));
            Assert.AreEqual("S3_NightResolve", Pick(EventPlace.Rest), "첫 휴식의 첫날에 나온다");
            history.RecordCompleted("S3_NightResolve");
            Assert.AreEqual("S3_Morning", Pick(EventPlace.Town, TownEventMoments.AfterRest), "첫날 밤 뒤 휴식 결과를 확인하면 나온다");
            Assert.AreNotEqual("S3_NightResolve", Pick(EventPlace.Rest));
            history.RecordCompleted("S3_Morning");
            Assert.IsNull(Pick(EventPlace.Town, TownEventMoments.AfterRest), "다음 휴식부터는 숙소로 돌아간다");
        }

        [Test]
        public void NightResolve_HasLogTitle() => Assert.AreEqual("결심", table.Events.First(e => e.Id == "S3_NightResolve").Title);

        [Test]
        public void NightResolve_LeavesRestLogText()
        {
            var node = YarnSourceScanner.Scan(File.ReadAllText(Path.Combine(Application.dataPath, "Content/Dialogue/Village.yarn"))).First(n => n.Title == "S3_NightResolve");
            var log = node.Lines.Single(l => l.CommandName == EventCommandSpecs.RestLog);
            CollectionAssert.AreEqual(new[] { "당신은 이피네를 지켜보며 결심을 세웠다." }, log.CommandArgs);
        }

        [Test]
        public void Unlocks_FollowVillageEvents()
        {
            var unlocks = AssetDatabase.LoadAssetAtPath<UnlockTableAsset>(TableAssetPaths.UnlockTable);
            string ConditionOf(string key) => unlocks.Rows.First(r => r.Key == key).Condition;
            Assert.AreEqual("seen:S3_VillageEnter", ConditionOf(UnlockKeys.Facility(TownFacilityIds.Inn)));
            Assert.AreEqual("flag:dinyal_shown", ConditionOf(UnlockKeys.CurrencyGold));
            Assert.AreEqual("seen:S3_NightResolve", ConditionOf(UnlockKeys.InnLeave));
            var tavern = unlocks.Rows.Single(r => r.Highlight);
            Assert.AreEqual((UnlockKeys.Facility(TownFacilityIds.Tavern), "seen:S3_Morning"), (tavern.Key, tavern.Condition));
            foreach (var key in new[] { UnlockKeys.InnRestDays, UnlockKeys.GoldConversion }) Assert.IsTrue(string.IsNullOrEmpty(ConditionOf(key)), key);
        }

        [Test]
        public void TavernGuide_AfterMorning_InTavernDistrict()
        {
            var talk = table.MiniTalks.Single(t => t.Id == "S3_TavernGuide");
            Assert.AreEqual(MiniTalkMoments.Category(TownFacilityCategoryIds.TavernDistrict), talk.Moment);
            Assert.AreEqual("S3_Morning", talk.Conditions.Single().Argument);
            Assert.AreEqual("ifine", talk.Lines.Single().Speaker);
        }

        [Test]
        public void MaskedPrayer_MatchesRule()
        {
            var text = File.ReadAllText(Path.Combine(Application.dataPath, "Content/Dialogue/Village.yarn"));
            var dash = new Func<int, string>(n => new string('—', n));   // 글자당 1개, 한 구간 최대 5개(148 §5.5)
            StringAssert.Contains($"ifine: {dash(1)}가 해야만 {dash(3)}.", text);
            StringAssert.Contains($"ifine: 나의 {dash(5)}디 모두{dash(5)}지 않도{dash(5)}", text);
        }
    }
}
