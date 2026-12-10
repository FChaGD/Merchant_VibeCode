using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>HP 저장소 보관·전투 결과 신호·명단 정리(설계 147 §4.1·§4.2).</summary>
    public class InMemoryUnitConditionRepositoryTests
    {
        private sealed class Merc : IMercenaryUnit
        {
            public Merc(string id) { Id = id; CharacterId = id; }
            public string Id { get; }
            public string CharacterId { get; }
            public string DisplayName => Id;
            public Sprite Icon => null;
            public FormationUnitKind Kind => FormationUnitKind.Character;
            public string Class => "Warrior";
        }

        // 실제 로스터처럼 상단 목록과 고용 명단 계약을 한 개체가 갖는다. 정리는 고용 명단 신호로만 일어나야 한다.
        private sealed class Roster : ICaravanRosterProvider, IHiredCharacterRoster
        {
            public readonly List<IFormationUnit> Units = new();
            public IReadOnlyList<IFormationUnit> GetRoster() => Units;
            public event Action RosterChanged;
            public event Action OnHiredChanged;
            public bool IsHired(string characterId) => Units.Exists(u => u.Id == characterId);
            public int CountHiredOfClass(string mercenaryClass) => 0;
            public bool TryAddHired(string characterId) => false;
            public void Remove(string id)
            {
                Units.RemoveAll(u => u.Id == id);
                OnHiredChanged?.Invoke();
                RosterChanged?.Invoke();
            }
            // 마차·시설 변경처럼 상단 목록 신호만 나는 경우.
            public void RemoveWithoutHiredSignal(string id)
            {
                Units.RemoveAll(u => u.Id == id);
                RosterChanged?.Invoke();
            }
        }

        private GameObject host;
        private CharacterStatsTableAsset table;
        private Roster roster;
        private InMemoryUnitConditionRepository repo;

        [SetUp]
        public void SetUp()
        {
            table = ScriptableObject.CreateInstance<CharacterStatsTableAsset>();
            typeof(CharacterStatsTableAsset).GetField("entries", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(table, new List<CharacterStatsEntry>
            {
                new() { Id = "A", MercenaryClass = "Warrior", MaxHp = 100f, SelfRecoveryRate = 50f },
                new() { Id = "B", MercenaryClass = "Warrior", MaxHp = 80f, SelfRecoveryRate = 30f },
            });
            roster = new Roster();
            roster.Units.Add(new Merc("A"));
            roster.Units.Add(new Merc("B"));
            host = new GameObject("Repo");
            repo = host.AddComponent<InMemoryUnitConditionRepository>();
            repo.Initialize(table, roster, roster);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(table);
        }

        [Test]
        public void ApplyBattleResult_RaisesBeforeAfter()
        {
            var raised = new List<(string, float, float)>();
            repo.BattleResultApplied += (id, before, after) => raised.Add((id, before, after));

            repo.ApplyBattleResult("A", 60f, died: false);   // 기록 없음 → 전투 전 = 최대 HP
            repo.ApplyBattleResult("A", 40f, died: false);   // 직전 기록 60

            CollectionAssert.AreEqual(new[] { ("A", 100f, 60f), ("A", 60f, 40f) }, raised);
            Assert.IsTrue(repo.TryGetCurrentHp("A", out var hp));
            Assert.AreEqual(40f, hp);
        }

        [Test]
        public void ApplyBattleResult_Died_NoSignal_ClearsHpAndCap()
        {
            var raised = 0;
            repo.BattleResultApplied += (_, _, _) => raised++;
            repo.SetRecoveryCap("A", 70f);

            repo.ApplyBattleResult("A", 0f, died: true);

            Assert.AreEqual(0, raised);
            Assert.IsTrue(repo.IsDead("A"));
            Assert.IsFalse(repo.TryGetCurrentHp("A", out _));
            Assert.IsFalse(repo.TryGetRecoveryCap("A", out _));
        }

        [Test]
        public void SetCurrentHp_ClampsToMax()
        {
            repo.SetCurrentHp("B", 500f);
            Assert.IsTrue(repo.TryGetCurrentHp("B", out var hp));
            Assert.AreEqual(80f, hp);
            repo.SetCurrentHp("B", -5f);
            repo.TryGetCurrentHp("B", out hp);
            Assert.AreEqual(0f, hp);
        }

        [Test]
        public void RosterRemoval_ClearsRecord()
        {
            repo.SetCurrentHp("A", 30f);
            repo.SetRecoveryCap("A", 50f);
            repo.ApplyBattleResult("B", 0f, died: true);

            roster.Remove("A");
            roster.Remove("B");

            Assert.IsFalse(repo.TryGetCurrentHp("A", out _));
            Assert.IsFalse(repo.TryGetRecoveryCap("A", out _));
            Assert.IsFalse(repo.IsDead("B"));
        }

        [Test]
        public void RosterChange_KeepsRecordsOfRemainingUnits()
        {
            repo.SetCurrentHp("A", 30f);
            roster.Remove("B");
            Assert.IsTrue(repo.TryGetCurrentHp("A", out var hp));
            Assert.AreEqual(30f, hp);
        }

        [Test]
        public void RosterSignalOnly_DoesNotCleanUp()
        {
            repo.SetCurrentHp("A", 30f);
            roster.RemoveWithoutHiredSignal("A");
            Assert.IsTrue(repo.TryGetCurrentHp("A", out _));
        }

        [Test]
        public void GetSelfRecoveryRate_ReadsTable_MissingIsZero()
        {
            Assert.AreEqual(50f, repo.GetSelfRecoveryRate("A"));
            Assert.AreEqual(30f, repo.GetSelfRecoveryRate("B"));
            Assert.AreEqual(0f, repo.GetSelfRecoveryRate("Unknown"));
        }

        [Test]
        public void TrackedUnitIds_ExcludesDead()
        {
            repo.ApplyBattleResult("B", 0f, died: true);
            CollectionAssert.AreEqual(new[] { "A" }, repo.TrackedUnitIds);
        }

        [Test]
        public void GetCurrentHpOrMax_FallsBackToMax()
        {
            Assert.AreEqual(100f, repo.GetCurrentHpOrMax("A"));
            Assert.AreEqual(0f, repo.GetMaxHp("Unknown"));
        }
    }
}
