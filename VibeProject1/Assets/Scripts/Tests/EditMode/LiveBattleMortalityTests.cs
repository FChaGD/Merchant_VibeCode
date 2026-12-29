using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 실제 상행 전투에서 사망 불가가 지켜지는지(기획 156 §3.4) - 캐릭터 표 → 사망 관리자 → BattleManager 주입 → 전투 규칙 → HP 저장소.
    /// 이 연결이 끊기면 이피네가 상행 종료 때 명단에서 영구 제거되므로 유닛 단위 테스트와 따로 둔다.
    /// </summary>
    public class LiveBattleMortalityTests
    {
        private sealed class Merc : IMercenaryUnit
        {
            public Merc(string id, string unitClass) { Id = id; Class = unitClass; }
            public string Id { get; }
            public string CharacterId => Id;
            public string DisplayName => Id;
            public Sprite Icon => null;
            public FormationUnitKind Kind => FormationUnitKind.Character;
            public string Class { get; }
        }

        private sealed class Roster : ICaravanRosterProvider
        {
            public readonly List<IFormationUnit> Units = new();
            public IReadOnlyList<IFormationUnit> GetRoster() => Units;
#pragma warning disable CS0067
            public event Action RosterChanged;
#pragma warning restore CS0067
        }

        private sealed class Resolver : IDependencyResolver
        {
            public readonly Dictionary<Type, object> Items = new();
            public T Resolve<T>() where T : class => (T)Items[typeof(T)];
            public bool TryResolve<T>(out T instance) where T : class
            {
                instance = Items.TryGetValue(typeof(T), out var found) ? (T)found : null;
                return instance != null;
            }
        }

        private GameObject host;

        [TearDown]
        public void TearDown()
        {
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
        }

        private static T Load<T>(string path) where T : ScriptableObject => AssetDatabase.LoadAssetAtPath<T>(path);

        private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);

        [Test]
        public void Ifine_SurvivesDefeat_WithOneHp_OthersDie()
        {
            var stats = Load<CharacterStatsTableAsset>(TableAssetPaths.CharacterStatsTable);
            var roster = new Roster();
            roster.Units.Add(new Merc("ifine", "Healer"));
            roster.Units.Add(new Merc("Warrior01", "Warrior"));

            host = new GameObject("LiveBattle");
            var formation = host.AddComponent<InMemoryFormationRepository>();
            var layout = FormationLayout.CreateDefault();
            layout.SetUnitId(layout.AnchorSlotIndex, "ifine");
            layout.SetUnitId(layout.AnchorSlotIndex + 1, "Warrior01");
            formation.Apply(layout);
            var conditions = host.AddComponent<InMemoryUnitConditionRepository>();
            conditions.Initialize(stats, roster, null);
            var mortality = host.AddComponent<CharacterMortalityManager>();
            mortality.Initialize(new TableCharacterCatalog(stats, Load<CharacterStringsTableAsset>(TableAssetPaths.CharacterStringsTable),
                Load<MercenaryClassStringsTableAsset>(TableAssetPaths.MercenaryClassStringsTable)));

            var rule = host.AddComponent<LiveBattleSimulationRule>();
            var so = new SerializedObject(rule);
            so.FindProperty("characterStatsTable").objectReferenceValue = stats;
            so.FindProperty("roleGroupMap").objectReferenceValue = Load<MercenaryRoleGroupMapAsset>(TableAssetPaths.MercenaryRoleGroupMap);
            so.FindProperty("enemyStatsTable").objectReferenceValue = Load<EnemyStatsTableAsset>(TableAssetPaths.EnemyStatsTable);
            so.FindProperty("enemyEncounterCompositionTable").objectReferenceValue = Load<EnemyEncounterCompositionTableAsset>(TableAssetPaths.EnemyEncounterCompositionTable);
            so.ApplyModifiedPropertiesWithoutUndo();
            Call(rule, "Awake");
            host.AddComponent<PlaceholderDefeatConsequenceRule>();

            var resolver = new Resolver();
            resolver.Items[typeof(IFormationRepository)] = formation;
            resolver.Items[typeof(ICaravanRosterProvider)] = roster;
            resolver.Items[typeof(IUnitConditionRepository)] = conditions;
            resolver.Items[typeof(ICharacterMortalityReader)] = mortality;
            var manager = host.AddComponent<BattleManager>();
            manager.ResolveDependencies(resolver);
            // 로딩의 유닛 그림 준비(Docs/설계/172번 §8)는 배치된 아군과 적 최대 인원을 받아야 한다.
            var expected = new List<IReadOnlyList<UnitCombatArt>>();
            manager.CollectExpectedUnits(expected);
            var maxEnemies = 0;
            foreach (var entry in Load<EnemyEncounterCompositionTableAsset>(TableAssetPaths.EnemyEncounterCompositionTable).Entries) maxEnemies = Mathf.Max(maxEnemies, entry.CountMax);
            Assert.AreEqual(2 + maxEnemies, expected.Count);

            BattleSimulationLoop simulation = null;
            BattleResult? result = null;
            rule.OnSimulationBuilt += built => simulation = built;
            rule.Evaluate(r => result = r);
            Assert.AreEqual(2, simulation.Allies.Count);
            var enemy = simulation.Enemies[0];
            foreach (var ally in new List<IBattleCombatant>(simulation.Allies)) ally.TakeDamage(9999f, enemy);
            for (var i = 0; i < 2000 && !simulation.IsAllyWiped; i++) simulation.Tick(0.05f);
            rule.ResumeSimulation();
            rule.AdvanceFrame(BattleTickClock.TickSeconds * 1.5f);

            Assert.IsNotNull(result, "전투가 끝나 결과를 냈다");
            Assert.AreEqual(BattleOutcome.Defeat, result.Value.Outcome);
            Assert.IsFalse(conditions.IsDead("ifine"));
            Assert.AreEqual(1f, conditions.GetCurrentHpOrMax("ifine"));
            Assert.IsTrue(conditions.IsDead("Warrior01"));
        }
    }
}
