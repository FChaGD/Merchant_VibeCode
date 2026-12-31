using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>이피네·지원가 실제 데이터(기획 156)와 사망 가능 여부 관리·합류 명령.</summary>
    public class IfineCharacterContentTests
    {
        private GameObject host;

        [TearDown]
        public void TearDown()
        {
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
        }

        private static T Load<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        private static TableCharacterCatalog Catalog() => new(Load<CharacterStatsTableAsset>(TableAssetPaths.CharacterStatsTable),
            Load<CharacterStringsTableAsset>(TableAssetPaths.CharacterStringsTable), Load<MercenaryClassStringsTableAsset>(TableAssetPaths.MercenaryClassStringsTable));

        private CharacterMortalityManager Mortality()
        {
            host = new GameObject("Mortality");
            var manager = host.AddComponent<CharacterMortalityManager>();
            manager.Initialize(Catalog());
            return manager;
        }

        [Test]
        public void Ifine_IsHealer_EventOnly_CannotDie()
        {
            Assert.IsTrue(Catalog().TryGet("ifine", out var p));
            Assert.AreEqual("이피네", p.Name);
            Assert.AreEqual("치유사", p.ClassLabel);
            Assert.IsTrue(p.ExcludedFromHiring);
            Assert.IsTrue(p.CannotDie);
            Assert.AreEqual(60f, p.Stats.MaxHp);
            Assert.AreEqual(6f, p.Stats.Attack);
            Assert.AreEqual(1, Catalog().All.Count(c => c.CannotDie), "다른 캐릭터는 기존처럼 사망 가능");
        }

        // 범용 치유사(기획 156 §3.6) - 전사·궁수와 같은 규칙: 고용 후보에 나오고, 사망할 수 있고, 직업당 2명으로 시작한다.
        [Test]
        public void GenericHealers_HireableMortal_AndIfineStaysNamed()
        {
            var catalog = Catalog();
            for (var i = 1; i <= 5; i++)
            {
                Assert.IsTrue(catalog.TryGet($"Healer0{i}", out var p));
                Assert.AreEqual($"치유사{i}", p.Name);
                Assert.AreEqual("Healer", p.MercenaryClass);
                Assert.IsFalse(p.ExcludedFromHiring);
                Assert.IsFalse(p.CannotDie);
            }
            Assert.AreEqual("Healer01", catalog.All.First(c => c.MercenaryClass == "Healer").CharacterId, "배틀 테스트 대표 능력치는 범용 치유사 것");

            host = new GameObject("Roster");
            var roster = host.AddComponent<PlaceholderCaravanRosterProvider>();
            roster.ResolveDependencies(new Resolver(catalog));
            Assert.AreEqual(3, roster.CountHiredOfClass("Healer"), "범용 2명 + 바로 시작할 때 함께 있는 이피네(§3.7)");
            var units = roster.GetRoster().OfType<IMercenaryUnit>().Where(u => u.Class == "Healer").ToList();
            Assert.AreEqual(1, units.Count(u => u.IsNamed));
            Assert.AreEqual("이피네", units.Single(u => u.IsNamed).DisplayName);
            Assert.IsTrue(units.Where(u => !u.IsNamed).All(u => u.DisplayName == "치유사"));
        }

        [Test]
        public void SupporterCatalog_DefaultsFirst_AllOptionsBuildable_Labeled()
        {
            Assert.IsTrue(Load<MercenaryRoleGroupMapAsset>(TableAssetPaths.MercenaryRoleGroupMap).TryGetRoleGroup("Healer", out var role));
            Assert.AreEqual("Supporter", role);
            Assert.IsTrue(Load<RoleGroupTacticsCatalogAsset>(TableAssetPaths.RoleGroupTacticsCatalog).TryGetEntry(role, out var entry));
            var strings = Load<RoleGroupTacticsStringsTableAsset>(TableAssetPaths.RoleGroupTacticsStringsTable);
            CollectionAssert.AreEqual(new[] { "LowestHpRatioAlly", "NearestAlly", "FrontlineAllyFirst", "RangedAllyFirst" }, entry.TargetPriorityOptions.Select(o => o.Value));
            CollectionAssert.AreEqual(new[] { "KeepRear", "ApproachHeal", "Stationary" }, entry.PositioningOptions.Select(o => o.Value));
            CollectionAssert.AreEqual(new[] { "KeepDistance", "FallBackOnHit", "HealFirst" }, entry.SelfPreservationOptions.Select(o => o.Value));
            var query = new LinearScanUnitSpatialQuery();
            foreach (var t in entry.TargetPriorityOptions)
            foreach (var p in entry.PositioningOptions)
            {
                Assert.IsTrue(HealerTacticsFactory.IsHealPriority(t.Value), t.Value);
                Assert.IsNotNull(HealerTacticsFactory.Create(t.Value, p.Value, query, new FrontlineFormationCoordinator(10f, "HuntToKill")));
            }
            foreach (var s in entry.SelfPreservationOptions)
            {
                Assert.IsNotNull(SelfPreservationModifierFactory.Create(s.Value));
                Assert.IsTrue(strings.TryGetSelfPreservationLabel(s.Value, out _), s.Value);
            }
            Assert.IsTrue(entry.TargetPriorityOptions.All(o => strings.TryGetTargetPriorityLabel(o.Value, out _)));
            Assert.IsTrue(entry.PositioningOptions.All(o => strings.TryGetPositioningLabel(o.Value, out _)));
        }

        [Test]
        public void Script_JoinsWithTenHp_AfterIntroduction_Quietly()
        {
            var text = File.ReadAllText(Path.Combine(Application.dataPath, "Content/Dialogue/FirstTrip.yarn"));
            var hello = text.IndexOf("ifine: 잘 부탁드려요.", StringComparison.Ordinal);
            var join = text.IndexOf("<<join ifine 10 quiet>>", StringComparison.Ordinal);
            Assert.Greater(hello, 0);
            Assert.Greater(join, hello);
            Assert.Less(join, text.IndexOf("이피네가 여정에 동행하기로 했다.", StringComparison.Ordinal));
        }

        [Test]
        public void Mortality_TableDefault_ScriptOverride_NewGameReset()
        {
            var manager = Mortality();
            Assert.IsFalse(manager.CanDie("ifine"));
            Assert.IsTrue(manager.CanDie("Warrior01"));
            Assert.IsTrue(manager.CanDie("unknown"));
            manager.SetCanDie("ifine", true);
            manager.SetCanDie("Warrior01", false);
            Assert.IsTrue(manager.CanDie("ifine"));
            Assert.IsFalse(manager.CanDie("Warrior01"));
            manager.ResetForNewGame();
            Assert.IsFalse(manager.CanDie("ifine"));
            Assert.IsTrue(manager.CanDie("Warrior01"));
        }

        private sealed class Host : IEventEffectHost
        {
            public readonly List<string> Lines = new();
            public bool IsRunning => true;
            public void PresentResult(string text, Action onDone) { Lines.Add(text); onDone?.Invoke(); }
            public bool TryShowCargoRecovery(Action onDone) => false;
            public void RequestBattle(Action onVictory) { }
        }

        private static void Finish(IEnumerator routine)
        {
            for (var i = 0; i < 100 && routine.MoveNext(); i++)
                if (routine.Current is IEnumerator inner) Finish(inner);
        }

        [Test]
        public void CanDieCommand_ChangesValue_BadValueWarns()
        {
            var manager = Mortality();
            var warnings = new List<string>();
            var effectHost = new Host();
            var commands = new EventEffectCommands(new EventEffectServices { Mortality = manager, Warn = warnings.Add }, effectHost);
            Finish(commands.CanDie("ifine", "True"));
            Assert.IsTrue(manager.CanDie("ifine"));
            Assert.IsEmpty(effectHost.Lines, "플레이어에게 알리지 않는다");
            Finish(commands.CanDie("ifine", "maybe"));
            Assert.IsTrue(manager.CanDie("ifine"));
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void StartingRoster_IncludesIfine_NewGameClears_JoinSetsHp_RestSummaryShowsRecovery()
        {
            host = new GameObject("Roster");
            var roster = host.AddComponent<PlaceholderCaravanRosterProvider>();
            roster.ResolveDependencies(new Resolver(Catalog()));
            Assert.IsTrue(roster.IsHired("ifine"), "오프닝 없이 바로 시작하면 함께 있다");
            Assert.IsFalse(roster.IsHired("Escort01"), "다른 이벤트 캐릭터는 들지 않는다");
            Assert.IsTrue(roster.IsHired("Healer02"), "이피네가 치유사 시작 인원을 차지하지 않는다");
            roster.ResetForNewGame();
            Assert.IsFalse(roster.IsHired("ifine"), "새 게임은 합류 이벤트까지 없다");

            var conditions = host.AddComponent<InMemoryUnitConditionRepository>();
            conditions.Initialize(Load<CharacterStatsTableAsset>(TableAssetPaths.CharacterStatsTable), roster, roster);
            var effects = new EventRosterEffects(Catalog(), roster, roster, null, null, null, conditions.SetCurrentHp);
            var effectHost = new Host();
            Finish(new EventEffectCommands(new EventEffectServices { Roster = effects }, effectHost).Join("ifine", 10, "quiet"));
            Assert.IsEmpty(effectHost.Lines);
            Assert.IsTrue(roster.IsHired("ifine"));
            Assert.AreEqual(10f, conditions.GetCurrentHpOrMax("ifine"));

            var recovery = host.AddComponent<CharacterRecoveryManager>();
            recovery.Initialize(conditions, null, null);
            var summary = new RestRecoverySummary(conditions, id => Catalog().TryGet(id, out var p) ? p.Name : id, 5);
            summary.Begin();
            Assert.AreEqual("이피네 HP 10 → 10 / 60", summary.Build());
            recovery.RecoverOneDay();
            Assert.AreEqual("이피네 HP 10 → 28 / 60", summary.Build());
            for (var i = 0; i < 2; i++) recovery.RecoverOneDay();
            Assert.AreEqual("이피네 HP 10 → 60 / 60", summary.Build(), "3일이면 모두 회복");
            summary.Begin();
            Assert.AreEqual(RestRecoverySummary.NoneHurt, summary.Build());

            foreach (var id in new[] { "Warrior01", "Warrior02", "Archer01" })
            {
                Assert.IsTrue(roster.TryAddHired(id), id);
                conditions.SetCurrentHp(id, 5f);
            }
            summary = new RestRecoverySummary(conditions, id => id, 2);
            summary.Begin();
            StringAssert.EndsWith("\n외 2명", summary.Build(), "줄 수를 넘으면 마지막 줄에 나머지 인원");
            Assert.AreEqual(2, summary.Build().Split('\n').Length);
        }

        private sealed class Resolver : IDependencyResolver
        {
            private readonly ICharacterCatalogReader catalog;
            public Resolver(ICharacterCatalogReader catalog) => this.catalog = catalog;
            public T Resolve<T>() where T : class => throw new NotSupportedException();
            public bool TryResolve<T>(out T value) where T : class
            {
                value = catalog as T;
                return value != null;
            }
        }
    }
}
