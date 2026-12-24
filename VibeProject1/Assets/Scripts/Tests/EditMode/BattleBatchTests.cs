using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Editor;
using NUnit.Framework;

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
