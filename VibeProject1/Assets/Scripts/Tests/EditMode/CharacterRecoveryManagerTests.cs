using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>회복 매니저 계기별 처리(설계 147 §5, 기획 146 §3.2·§3.3). 저장소는 실제 인메모리 구현을 쓴다.</summary>
    public class CharacterRecoveryManagerTests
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

        private sealed class Roster : ICaravanRosterProvider
        {
            public readonly List<IFormationUnit> Units = new();
            public IReadOnlyList<IFormationUnit> GetRoster() => Units;
#pragma warning disable CS0067
            public event Action RosterChanged;
#pragma warning restore CS0067
        }

        private sealed class Checks : ITripCheckSignal
        {
            public event Action RecoveryCheck;
#pragma warning disable CS0067
            public event Action BattleCheck;
            public event Action DialogueCheck;
            public event Action EventCheck;
#pragma warning restore CS0067
            public float SecondsUntil(TripCheckKind kind) => 0f;
            public void Recover() => RecoveryCheck?.Invoke();
            public bool HasRecoveryListener => RecoveryCheck != null;
        }

        private sealed class Milestones : ITripMilestoneSource
        {
            public event Action<TripMilestone> Raised;
            public void Raise(TripMilestone milestone) => Raised?.Invoke(milestone);
        }

        private GameObject host;
        private CharacterStatsTableAsset table;
        private InMemoryUnitConditionRepository repo;
        private CharacterRecoveryManager manager;
        private Checks checks;
        private Milestones milestones;

        [SetUp]
        public void SetUp()
        {
            table = ScriptableObject.CreateInstance<CharacterStatsTableAsset>();
            typeof(CharacterStatsTableAsset).GetField("entries", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(table, new List<CharacterStatsEntry>
            {
                new() { Id = "A", MercenaryClass = "Warrior", MaxHp = 100f, SelfRecoveryRate = 50f },
                new() { Id = "B", MercenaryClass = "Warrior", MaxHp = 100f, SelfRecoveryRate = 50f },
            });
            var roster = new Roster();
            roster.Units.Add(new Merc("A"));
            roster.Units.Add(new Merc("B"));
            host = new GameObject("Recovery");
            repo = host.AddComponent<InMemoryUnitConditionRepository>();
            repo.Initialize(table, roster, null);
            checks = new Checks();
            milestones = new Milestones();
            manager = host.AddComponent<CharacterRecoveryManager>();
            manager.Initialize(repo, checks, milestones);
        }

        [TearDown]
        public void TearDown()
        {
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(table);
        }

        private float Hp(string id) => repo.GetCurrentHpOrMax(id);

        [Test]
        public void BattleDamage_SetsCap()
        {
            repo.SetCurrentHp("A", 80f);
            repo.ApplyBattleResult("A", 40f, died: false);
            Assert.IsTrue(repo.TryGetRecoveryCap("A", out var cap));
            Assert.AreEqual(60f, cap, 1e-4f);
        }

        [Test]
        public void BattleWithoutDamage_KeepsPreviousCap()
        {
            repo.SetCurrentHp("A", 80f);
            repo.ApplyBattleResult("A", 40f, died: false);   // 상한 60
            checks.Recover();                                 // 45
            repo.ApplyBattleResult("A", 45f, died: false);    // 피해 없음

            Assert.IsTrue(repo.TryGetRecoveryCap("A", out var cap));
            Assert.AreEqual(60f, cap, 1e-4f);
            checks.Recover();
            Assert.AreEqual(50f, Hp("A"), 1e-4f);
        }

        [Test]
        public void NewDamage_ReplacesCap()
        {
            repo.SetCurrentHp("A", 80f);
            repo.ApplyBattleResult("A", 40f, died: false);   // 상한 60
            repo.ApplyBattleResult("A", 20f, died: false);   // 전투 전 40, 피해 20 → 30
            Assert.IsTrue(repo.TryGetRecoveryCap("A", out var cap));
            Assert.AreEqual(30f, cap, 1e-4f);
        }

        [Test]
        public void RecoveryCheck_AddsFiveUpToCap_IncludesUnplaced()
        {
            // 배치 여부를 보지 않는다 - 저장소의 보유 캐릭터 전원이 대상(기획 146 §3.3 대상).
            repo.SetCurrentHp("A", 80f);
            repo.ApplyBattleResult("A", 52f, died: false);   // 피해 28 → 상한 66
            repo.SetCurrentHp("B", 90f);
            repo.ApplyBattleResult("B", 80f, died: false);   // 피해 10 → 상한 85

            checks.Recover();
            Assert.AreEqual(57f, Hp("A"), 1e-4f);
            Assert.AreEqual(85f, Hp("B"), 1e-4f);
            Assert.IsFalse(repo.TryGetRecoveryCap("B", out _), "상한에 닿으면 상한을 지운다");

            checks.Recover();
            checks.Recover();
            Assert.AreEqual(66f, Hp("A"), 1e-4f);
            Assert.AreEqual(85f, Hp("B"), 1e-4f);
        }

        [Test]
        public void TripEnded_RecoversToCap_ClearsCap()
        {
            repo.SetCurrentHp("A", 80f);
            repo.ApplyBattleResult("A", 40f, died: false);   // 상한 60

            milestones.Raise(TripMilestone.TripEnded);

            Assert.AreEqual(60f, Hp("A"), 1e-4f);
            Assert.IsFalse(repo.TryGetRecoveryCap("A", out _));
        }

        [Test]
        public void OtherMilestones_DoNotRecover()
        {
            repo.SetCurrentHp("A", 80f);
            repo.ApplyBattleResult("A", 40f, died: false);
            milestones.Raise(TripMilestone.MidCityArrived);
            milestones.Raise(TripMilestone.TripStarted);
            Assert.AreEqual(40f, Hp("A"), 1e-4f);
        }

        [Test]
        public void RestDay_AddsThirtyPercent_IgnoresCap()
        {
            repo.SetCurrentHp("A", 80f);
            repo.ApplyBattleResult("A", 40f, died: false);   // 상한 60

            ((IRestDayRecovery)manager).RecoverOneDay();

            Assert.AreEqual(70f, Hp("A"), 1e-4f);
            Assert.AreEqual(100f, Hp("B"), 1e-4f);
            checks.Recover();
            Assert.AreEqual(70f, Hp("A"), 1e-4f, "상한을 넘은 상태에서 자가 회복이 HP를 깎지 않는다");
        }

        [Test]
        public void DeadUnits_NotRecovered()
        {
            repo.ApplyBattleResult("B", 0f, died: true);
            ((IRestDayRecovery)manager).RecoverOneDay();
            checks.Recover();
            milestones.Raise(TripMilestone.TripEnded);
            Assert.IsFalse(repo.TryGetCurrentHp("B", out _));
            Assert.IsTrue(repo.IsDead("B"));
        }

        [Test]
        public void Reinitialize_UnbindsPreviousSignals()
        {
            // EditMode에선 OnDestroy가 불리지 않는다 - 같은 해제 경로(Unbind)를 재초기화로 확인한다.
            manager.Initialize(repo, new Checks(), new Milestones());
            Assert.IsFalse(checks.HasRecoveryListener);
        }
    }
}
