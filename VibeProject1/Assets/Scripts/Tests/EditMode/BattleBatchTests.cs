using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 전투 반복 실행기(설계 160 §7). 실제 규칙의 비공개 멤버 이름에 기대므로, 이름이 바뀌면 여기서 먼저 드러나게 실제 자산으로 돌린다.
    /// </summary>
    public class BattleBatchTests
    {
        private static BattleBatchScenario Scenario(string units, string enemyType = null, int enemyCount = 0)
        {
            var scenario = new BattleBatchScenario { name = "시험", enemyType = enemyType, enemyCount = enemyCount };
            var column = 0;
            foreach (var id in units.Split(' ')) scenario.units.Add(new BattleBatchUnit { id = id, column = column++ });
            return scenario;
        }

        private static List<BattleBatchRecord> Run(BattleBatchScenario scenario, int battles, int seed = 1000)
        {
            using var arena = new BattleBatchArena(scenario);
            return Enumerable.Range(seed, battles).Select(arena.RunBattle).ToList();
        }

        private static string Line(BattleBatchRecord r) => $"{r.Outcome} {r.Seconds} {r.EnemyType} {r.EnemyCount} {string.Join(",", r.HpRatio)}";

        [Test]
        public void SameSeed_SameResult_EvenAfterOtherBattles_AndGlobalRandomIsUntouched()
        {
            UnityEngine.Random.InitState(7);
            var before = UnityEngine.Random.state;
            var records = Run(Scenario("Wagon01 Warrior01 Archer01 Healer01"), 4);
            Assert.AreEqual(before, UnityEngine.Random.state);
            Assert.AreEqual(Line(records[3]), Line(Run(Scenario("Wagon01 Warrior01 Archer01 Healer01"), 1, 1003)[0]), "앞 판의 상태가 남지 않는다");
            Assert.Greater(records.Select(Line).Distinct().Count(), 1, "seed가 다르면 다른 판이다");
        }

        [Test]
        public void FixedEnemies_AreUsed_CountFallsBackToTableRange()
        {
            Assert.IsTrue(Run(Scenario("Wagon01 Warrior01", "Monster", 1), 3).All(r => r.EnemyType == "Monster" && r.EnemyCount == 1));
            Assert.IsTrue(Run(Scenario("Wagon01 Warrior01", "Marauder"), 5).All(r => r.EnemyType == "Marauder" && r.EnemyCount is >= 3 and <= 5));
        }

        [Test]
        public void Defeat_IsRecorded_IfineNeverDies()
        {
            var records = Run(Scenario("Wagon01 Warrior01 ifine", "Adversary", 12), 3);
            foreach (var record in records)
            {
                Assert.AreEqual(BattleBatchOutcome.Defeat, record.Outcome);
                Assert.AreNotEqual(BattleDefeatCause.None, record.DefeatCause);
                Assert.IsFalse(record.Died[1], "사망 불가 설정이 실제 게임처럼 전달된다");
            }
            Assert.IsTrue(records.Any(r => r.Died[0]));
        }

        [Test]
        public void Tactics_AreApplied_AndShownInSettings()
        {
            var scenario = Scenario("Wagon01 Warrior01 Archer01");
            scenario.party.pursuit = "HoldPosition";
            scenario.roles.Add(new BattleBatchRole { roleGroup = "Frontline", positioning = "Blocking" });
            using var arena = new BattleBatchArena(scenario);
            StringAssert.Contains("HoldPosition", arena.Result.Settings);
            StringAssert.Contains("/ Blocking /", arena.Result.Settings);
            arena.Result.Records.Add(arena.RunBattle(1));
            StringAssert.Contains("| 시험 | 1 |", BattleBatchReport.Build(new[] { arena.Result }, 0));
            StringAssert.Contains("| 적끼리 | 교전 중 |", BattleBatchReport.Build(new[] { arena.Result }, 0));
        }

        [Test]
        public void Overlap_IsSplitByPairKindAndPhase_AndSkipsAbsentUnits()
        {
            var meter = new BattleBatchOverlapMeter(4, 0.5f);
            // 아군 2, 적 2. 첫 공격 전에는 적 둘이 같은 자리에서 출발한다.
            meter.Sample(new Vector2?[] { new(0f, 0f), new(2f, 0f), new(9f, 0f), new(9f, 0f) }, 2, false, 0.5f);
            // 교전: 적끼리 0.4m, 아군 1과 적 1이 0.2m. 다음 틱에는 적 1이 죽어 빠진다.
            for (var i = 0; i < 2; i++) meter.Sample(new Vector2?[] { new(0f, 0f), new(2f, 0f), new(2f, 0.2f), new(2f, 0.6f) }, 2, true, 1f + i);
            meter.Sample(new Vector2?[] { new(0f, 0f), new(2f, 0f), null, new(2f, 0.6f) }, 2, true, 3f);

            var spawn = meter.Get(BattleBatchPairKind.Enemies, false);
            Assert.AreEqual((2, 2, 2, 1), (spawn.UnitTicks, spawn.OverlappedUnitTicks, spawn.DeepUnitTicks, spawn.PeakPairs));
            var enemies = meter.Get(BattleBatchPairKind.Enemies, true);
            Assert.AreEqual((4, 4, 0, 1), (enemies.UnitTicks, enemies.OverlappedUnitTicks, enemies.DeepUnitTicks, enemies.PeakPairs));
            Assert.AreEqual(1f, enemies.LongestSeconds, 0.001f, "등장 때의 겹침은 교전 지속 시간에 넣지 않는다");
            Assert.AreEqual(1f, enemies.PeakSeconds, 0.001f);
            var opponents = meter.Get(BattleBatchPairKind.Opponents, true);
            Assert.AreEqual((11, 4, 4), (opponents.UnitTicks, opponents.OverlappedUnitTicks, opponents.DeepUnitTicks));
            Assert.AreEqual(0.2f, opponents.MinDistance, 0.001f);
            Assert.AreEqual(0, meter.Get(BattleBatchPairKind.Allies, true).PeakPairs);
        }

        [Test]
        public void Motion_IsMeasured_AndCrowdRuleKeepsUnitsApart()
        {
            var records = Run(Scenario("Wagon01 Warrior01 Warrior02 ShieldBearer01", "Marauder", 12), 4);
            Assert.Greater(records[0].Overlap.Get(BattleBatchPairKind.Enemies, false).PeakPairs, 50, "적은 한 점에서 등장한다");
            Assert.Greater(records.Sum(r => r.Motion.ApproachTicks), 0);
            Assert.Greater(records.Sum(r => r.Motion.MovingTicks), 0);
            Assert.Less((float)records.Sum(r => r.Motion.OverlappedTicks) / records.Sum(r => r.Motion.UnitTicks), 0.01f, "교전 중 겹침 1% 미만(설계 161 §7)");
            // 원인 분해가 실제 밀어내기를 읽는지 - 한 점에서 등장한 적은 밀려서만 벌어지므로 반드시 상한에 닿는다.
            Assert.IsTrue(records.All(r => r.Motion.MaxSpeed > UnitCrowdTuning.MaxPushSpeed));
        }

        [Test]
        public void BadInput_IsRejected()
        {
            void Rejects(BattleBatchScenario scenario, string reason = "") =>
                StringAssert.Contains(reason, Assert.Throws<ArgumentException>(() => new BattleBatchArena(scenario).Dispose()).Message);
            Rejects(Scenario("Wagon01 Nobody"));
            Rejects(Scenario("Wagon01 Warrior01 Warrior01"));
            Rejects(Scenario("Wagon01"));
            Rejects(Scenario("Wagon01 Warrior01", "Dragon"));
            Rejects(Scenario("Wagon01 Warrior01", null, 3));
            Rejects(Scenario("Wagon01 Warrior01 Warrior02 Warrior03 Warrior04"), "대열 밖");
            var tactics = Scenario("Wagon01 Warrior01");
            tactics.party.pursuit = "Typo";
            Rejects(tactics);
            Assert.Throws<ArgumentException>(() => BattleBatchMenu.Parse("{\"battles\":0,\"scenarios\":[{}]}"));
            Assert.Throws<ArgumentException>(() => BattleBatchMenu.Parse("{}"));
        }
    }
}
