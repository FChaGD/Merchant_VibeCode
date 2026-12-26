using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Core.Editor.Art;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// 조건 하나의 전투 환경(설계 160 §3). 전투 규칙을 다시 만들지 않고 실제 규칙(LiveBattleSimulationRule)과 저장소를 숨긴 오브젝트에 붙여 쓴다 -
    /// 규칙의 내용이 바뀌면 그대로 따라가게 하기 위해서다. 주입도 실제 게임과 같은 BattleManager를 거친다.
    /// 단, 여기 적은 등록·테이블·진행 반복문은 게임 쪽이 바뀌어도 따라가지 않는다 - 실행 전에 대조한다(설계 160 §10).
    /// HP 저장소는 일부러 등록하지 않는다 - 없으면 규칙이 매 판 최대 HP로 시작한다. 내구도는 전투가 아니라 정산이 저장하므로 매 판 최대치다.
    /// </summary>
    public sealed class BattleBatchArena : IDisposable
    {
        // 게임과 같은 틱 간격 - 다르면 전투 결과가 달라진다(설계 162 §3).
        public const float TickSeconds = BattleTickClock.TickSeconds;
        // 이 시간을 넘으면 끝나지 않는 전투로 본다.
        private const float MaxSeconds = 300f;

        private readonly GameObject host;
        private readonly LiveBattleSimulationRule rule;
        private readonly BattleBatchMotionProbe probe = new();
        private BattleSimulationLoop simulation;

        public BattleBatchScenarioResult Result { get; }

        public BattleBatchArena(BattleBatchScenario scenario)
        {
            Result = new BattleBatchScenarioResult { Name = string.IsNullOrEmpty(scenario.name) ? "이름 없음" : scenario.name };
            host = new GameObject("BattleBatchArena") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var characterStats = Load<CharacterStatsTableAsset>(TableAssetPaths.CharacterStatsTable);
                var enemyStats = Load<EnemyStatsTableAsset>(TableAssetPaths.EnemyStatsTable);
                var enemyComposition = Load<EnemyEncounterCompositionTableAsset>(TableAssetPaths.EnemyEncounterCompositionTable);
                var roleGroupMap = Load<MercenaryRoleGroupMapAsset>(TableAssetPaths.MercenaryRoleGroupMap);
                var characters = new TableCharacterCatalog(characterStats, Load<CharacterStringsTableAsset>(TableAssetPaths.CharacterStringsTable),
                    Load<MercenaryClassStringsTableAsset>(TableAssetPaths.MercenaryClassStringsTable));

                var services = host.AddComponent<DependencyManager>();
                services.Register<ICharacterCatalogReader>(characters);
                services.Register<ICaravanAssetCatalogReader>(new TableCaravanAssetCatalog(
                    Load<CaravanAssetTableAsset>(TableAssetPaths.WagonTable), Load<CaravanAssetStringsTableAsset>(TableAssetPaths.WagonStrings),
                    Load<CaravanAssetTableAsset>(TableAssetPaths.FacilityTable), Load<CaravanAssetStringsTableAsset>(TableAssetPaths.FacilityStrings)));
                // 화면에 그리지 않아도 필요하다 - 타격 시점을 공격 그림에서 읽으므로 빼면 즉시 피해가 되어 결과가 달라진다.
                services.Register<IUnitVisualReader>(new UnitArtSource(Required(UnitAnimationExporter.LoadLibrary(), "유닛 그림 라이브러리가 없다.")));

                var roster = Add<PlaceholderCaravanRosterProvider>(services);
                roster.ResetForNewGame(); // 시작 보유분을 비우고 조건 파일의 편성만 남긴다.
                Add<CaravanAssetDurabilityManager>(services);
                var formation = Add<InMemoryFormationRepository>(services);
                var tactics = host.AddComponent<InMemoryTacticsRepository>();
                var roleCatalog = Load<RoleGroupTacticsCatalogAsset>(TableAssetPaths.RoleGroupTacticsCatalog);
                var partyCatalog = Load<PartyTacticsPolicyCatalogAsset>(TableAssetPaths.PartyPolicyCatalog);
                SetFields(tactics, ("catalog", roleCatalog), ("partyPolicyCatalog", partyCatalog));
                tactics.RegisterSelf(services);
                var mortality = host.AddComponent<CharacterMortalityManager>();
                mortality.Initialize(characters);
                services.Register<ICharacterMortalityReader>(mortality);

                var layout = PlaceUnits(scenario, roster, characters);
                formation.Apply(layout);
                ApplyTactics(scenario, tactics, roleCatalog, partyCatalog);

                rule = host.AddComponent<LiveBattleSimulationRule>();
                SetFields(rule, ("characterStatsTable", characterStats), ("roleGroupMap", roleGroupMap),
                    ("enemyStatsTable", enemyStats), ("enemyEncounterCompositionTable", enemyComposition));
                Member(typeof(LiveBattleSimulationRule).GetMethod("Awake", PrivateInstance), "Awake").Invoke(rule, null);
                var enemies = UseFixedEnemies(scenario, enemyStats, enemyComposition);
                host.AddComponent<PlaceholderDefeatConsequenceRule>(); // BattleManager가 요구한다. 전투 중에는 쓰지 않는다.
                host.AddComponent<BattleManager>().ResolveDependencies(services);
                rule.OnSimulationBuilt += built => simulation = built;

                Result.Settings = Describe(layout, roster, tactics, roleGroupMap, enemies);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
        }

        /// <summary>한 판을 끝까지 돌린다. 전투 규칙이 전역 난수를 쓰므로 판마다 시작값을 고정하고 끝나면 원래 상태로 되돌린다.</summary>
        public BattleBatchRecord RunBattle(int seed)
        {
            var previous = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(seed);
                rule.Evaluate(_ => { });
                return Simulate(seed);
            }
            finally
            {
                rule.StopSimulation();
                UnityEngine.Random.state = previous;
            }
        }

        private BattleBatchRecord Simulate(int seed)
        {
            var allies = simulation.Allies;
            var enemies = simulation.Enemies;
            if (allies.Count != Result.Characters.Count)
                throw new InvalidOperationException($"전투에 나온 캐릭터 수({allies.Count})가 편성({Result.Characters.Count})과 다르다.");

            var record = new BattleBatchRecord
            {
                Seed = seed,
                EnemyCount = enemies.Count,
                EnemyType = enemyTypeOfLastBattle(),
                Died = new bool[allies.Count],
                Fled = new bool[allies.Count],
                HpRatio = new float[allies.Count],
            };
            for (var i = 0; i < allies.Count; i++)
            {
                var index = i;
                allies[i].OnFled += () => record.Fled[index] = true;
            }
            foreach (var enemy in enemies) enemy.OnFled += () => record.EnemiesFled++;

            var units = allies.Concat(enemies).ToList();
            var positions = new Vector2?[units.Count];
            var engaged = false;
            foreach (var unit in units) unit.OnAttackStarted += _ => engaged = true;
            record.Overlap = new BattleBatchOverlapMeter(units.Count, TickSeconds);
            probe.BeginBattle(units);
            record.OverlapCauses = new BattleBatchOverlapCauses(units, probe, TickSeconds);
            record.Motion = new BattleBatchMotionMeter(units, TickSeconds);

            var ticks = 0;
            var maxTicks = Mathf.CeilToInt(MaxSeconds / TickSeconds);
            // 판정 순서는 실제 규칙의 틱 처리와 같다 - 같은 틱에 양쪽 조건이 겹치면 승리.
            while (!simulation.IsEnemyWiped && !simulation.IsDefeated && ticks < maxTicks)
            {
                simulation.Tick(TickSeconds);
                ticks++;
                for (var i = 0; i < units.Count; i++) positions[i] = units[i].IsAlive && !units[i].IsFleeing ? units[i].Position : null;
                record.Overlap.Sample(positions, allies.Count, engaged, ticks * TickSeconds);
                record.OverlapCauses.Sample();
                record.Motion.Sample(engaged);
            }

            record.Seconds = ticks * TickSeconds;
            record.Outcome = simulation.IsEnemyWiped ? BattleBatchOutcome.Victory : simulation.IsDefeated ? BattleBatchOutcome.Defeat : BattleBatchOutcome.Unfinished;
            record.DefeatCause = record.Outcome == BattleBatchOutcome.Defeat ? simulation.DefeatCause : BattleDefeatCause.None;
            for (var i = 0; i < allies.Count; i++)
            {
                record.Died[i] = allies[i].CurrentHp <= 0f;
                record.HpRatio[i] = Mathf.Max(0f, allies[i].CurrentHp) / allies[i].MaxHp;
            }
            foreach (var unit in simulation.ProtectedUnits.OfType<BattleProtectedUnit>().Where(u => !u.IsAlive))
            {
                if (unit.Kind == ProtectedUnitKind.Wagon) record.WagonsDestroyed++;
                else record.FacilitiesDestroyed++;
            }
            return record;
        }

        private FormationLayout PlaceUnits(BattleBatchScenario scenario, PlaceholderCaravanRosterProvider roster, ICharacterCatalogReader characters)
        {
            var layout = FormationLayout.CreateDefault();
            var centerColumn = layout.AnchorSlotIndex % layout.ColumnCount;
            var centerRow = layout.AnchorSlotIndex / layout.ColumnCount;
            foreach (var unit in scenario.units)
            {
                var column = centerColumn + unit.column;
                var row = centerRow + unit.row;
                if (column < 0 || column >= layout.ColumnCount || row < 0 || row >= layout.RowCount) throw Invalid($"'{unit.id}'의 자리({unit.column}, {unit.row})가 판 밖이다.");
                var slot = row * layout.ColumnCount + column;
                if (layout.GetUnitId(slot) != null) throw Invalid($"자리({unit.column}, {unit.row})에 유닛이 둘 이상이다.");

                string placedId;
                if (characters.TryGet(unit.id, out _))
                {
                    if (!roster.TryAddHired(unit.id)) throw Invalid($"캐릭터 '{unit.id}'가 두 번 들어 있다.");
                    placedId = unit.id;
                }
                else if (!roster.TryAddOwned(unit.id, out placedId)) throw Invalid($"'{unit.id}'는 캐릭터·마차·시설 테이블에 없는 Id다.");
                layout.SetUnitId(slot, placedId);
            }

            // 게임에서 만들 수 없는 대열로 통계를 내지 않는다.
            var lookup = FormationAreaRules.LookupFrom(roster);
            var check = FormationAreaRules.Validate(layout.Clone(), lookup, Array.Empty<FormationAreaPin>());
            if (!check.Accepted) throw Invalid("마차가 서로 연결되지 않는다.");
            if (check.ReleasedUnitIds.Count > 0) throw Invalid($"대열 밖에 놓인 유닛이 있다: {string.Join(", ", check.ReleasedUnitIds)}");

            // 규칙이 칸 순서로 아군을 만들므로 같은 순서로 이름을 모은다.
            for (var slot = 0; slot < layout.SlotCount; slot++)
            {
                var id = layout.GetUnitId(slot);
                if (id != null && characters.TryGet(id, out var profile)) Result.Characters.Add($"{profile.Name}({id})");
            }
            if (Result.Characters.Count == 0) throw Invalid("캐릭터가 한 명도 없다.");
            return layout;
        }

        private void ApplyTactics(BattleBatchScenario scenario, ITacticsRepository tactics, RoleGroupTacticsCatalogAsset roleCatalog, PartyTacticsPolicyCatalogAsset partyCatalog)
        {
            var party = scenario.party ?? new BattleBatchParty();
            var current = tactics.GetPartySettings();
            tactics.SetPartySettings(new PartyTacticsSettings(
                Pick(party.recognition, current.RecognitionType, partyCatalog.RecognitionOptions.Select(o => o.Value), "적 인식"),
                Pick(party.radius, current.RadiusPreset, partyCatalog.RadiusOptions.Select(o => o.Value), "활동 반경"),
                Pick(party.pursuit, current.Pursuit, partyCatalog.PursuitOptions.Select(o => o.Value), "추적")));

            foreach (var role in scenario.roles ?? new List<BattleBatchRole>())
            {
                if (!roleCatalog.TryGetEntry(role.roleGroup, out var entry)) throw Invalid($"역할군 '{role.roleGroup}'이 없다.");
                var basis = tactics.GetRoleGroupOverride(role.roleGroup);
                tactics.SetRoleGroupOverride(role.roleGroup, new RoleGroupTacticsOverride(true,
                    Pick(role.targetPriority, basis.TargetPriority, entry.TargetPriorityOptions.Select(o => o.Value), "우선 대상"),
                    Pick(role.positioning, basis.Positioning, entry.PositioningOptions.Select(o => o.Value), "자리 잡기"),
                    Pick(role.selfPreservation, basis.SelfPreservation, entry.SelfPreservationOptions.Select(o => o.Value), "자기 보호")));
            }
        }

        private string Pick(string requested, string fallback, IEnumerable<string> options, string label)
        {
            if (string.IsNullOrEmpty(requested)) return fallback;
            var all = options.ToList();
            return all.Contains(requested) ? requested : throw Invalid($"{label} 값 '{requested}'가 없다. 가능한 값: {string.Join(", ", all)}");
        }

        // 적 구성은 규칙이 내부에서 정한다. 이 도구 때문에 게임 코드에 설정 통로를 열지 않으려고 필드를 감싼 공급자로 바꾼다.
        private string UseFixedEnemies(BattleBatchScenario scenario, EnemyStatsTableAsset stats, EnemyEncounterCompositionTableAsset composition)
        {
            var hasType = !string.IsNullOrEmpty(scenario.enemyType);
            if (scenario.enemyCount < 0 || (!hasType && scenario.enemyCount > 0)) throw Invalid("적 수는 적 종류와 함께, 0 이상으로 적는다.");

            var source = new TableEnemyTypeCompositionProvider(stats, composition);
            var range = default((int Min, int Max));
            if (hasType)
            {
                if (!stats.TryGetEntry(scenario.enemyType, out _) || !composition.TryGetEntry(scenario.enemyType, out var entry))
                    throw Invalid($"적 종류 '{scenario.enemyType}'이 없다. 가능한 값: {string.Join(", ", stats.Entries.Select(e => e.EnemyType))}");
                range = scenario.enemyCount > 0 ? (scenario.enemyCount, scenario.enemyCount) : (entry.CountMin, entry.CountMax);
            }

            var provider = new EnemySource(source, hasType ? scenario.enemyType : null, range.Min, range.Max);
            Member(typeof(LiveBattleSimulationRule).GetField("enemyProvider", PrivateInstance), "enemyProvider").SetValue(rule, provider);
            enemyTypeOfLastBattle = () => provider.LastType;
            return !hasType ? "무작위(게임과 같음)" : range.Min == range.Max ? $"{scenario.enemyType} {range.Min}" : $"{scenario.enemyType} {range.Min}~{range.Max}";
        }

        private Func<string> enemyTypeOfLastBattle;

        private sealed class EnemySource : IEnemyCompositionProvider
        {
            private readonly TableEnemyTypeCompositionProvider source;
            private readonly string type;
            private readonly int min;
            private readonly int max;
            public string LastType { get; private set; }

            public EnemySource(TableEnemyTypeCompositionProvider source, string type, int min, int max)
            {
                this.source = source;
                this.type = type;
                this.min = min;
                this.max = max;
            }

            public IReadOnlyList<BattleUnitStats> GetEncounterComposition()
            {
                var result = type == null
                    ? source.GetEncounterComposition()
                    : Enumerable.Repeat(source.GetStatsForType(type), UnityEngine.Random.Range(min, max + 1)).ToList();
                LastType = result.Count > 0 ? result[0].EnemyType : null;
                return result;
            }
        }

        private static string Describe(FormationLayout layout, ICaravanRosterProvider roster, ITacticsReader tactics, MercenaryRoleGroupMapAsset roleGroupMap, string enemies)
        {
            var lookup = FormationAreaRules.LookupFrom(roster);
            var units = new List<string>();
            var roles = new List<string>();
            for (var slot = 0; slot < layout.SlotCount; slot++)
            {
                var unit = lookup(layout.GetUnitId(slot));
                if (unit == null) continue;
                units.Add($"{unit.Id}({slot % layout.ColumnCount - layout.AnchorSlotIndex % layout.ColumnCount}, {slot / layout.ColumnCount - layout.AnchorSlotIndex / layout.ColumnCount})");
                if (unit is IMercenaryUnit mercenary && roleGroupMap.TryGetRoleGroup(mercenary.Class, out var role) && !roles.Contains(role)) roles.Add(role);
            }
            var party = tactics.GetPartySettings();
            var lines = new List<string>
            {
                $"- 편성: {string.Join(", ", units)}",
                $"- 적: {enemies}",
                $"- 파티 지시: {party.RecognitionType} / {party.RadiusPreset} / {party.Pursuit}",
            };
            foreach (var role in roles)
            {
                var value = tactics.GetRoleGroupOverride(role);
                lines.Add($"- {role} 지시: {value.TargetPriority} / {value.Positioning} / {value.SelfPreservation}");
            }
            return string.Join("\n", lines);
        }

        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        private static T Member<T>(T member, string name) where T : class =>
            member ?? throw new InvalidOperationException($"{nameof(LiveBattleSimulationRule)}의 '{name}'을 찾지 못했다 - 이름이 바뀌었으면 {nameof(BattleBatchArena)}도 고친다.");

        private T Add<T>(DependencyManager services) where T : MonoBehaviour, IManagedComponent
        {
            var component = host.AddComponent<T>();
            component.RegisterSelf(services);
            component.ResolveDependencies(services);
            return component;
        }

        private static T Load<T>(string path) where T : UnityEngine.Object =>
            Required(AssetDatabase.LoadAssetAtPath<T>(path), $"테이블 자산이 없다: {path}(Tools > Game > Table > Import All).");

        // Unity 객체는 ??가 파괴된 참조를 걸러 내지 못해 == 로 비교한다.
        private static T Required<T>(T asset, string message) where T : UnityEngine.Object =>
            asset == null ? throw new InvalidOperationException(message) : asset;

        private static void SetFields(UnityEngine.Object target, params (string Name, UnityEngine.Object Value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in fields) so.FindProperty(name).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private ArgumentException Invalid(string message) => new($"[{Result.Name}] {message}");
    }
}
