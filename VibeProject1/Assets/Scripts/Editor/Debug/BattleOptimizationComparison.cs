using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using Game.Core.Editor.Art;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Core.Editor
{
    /// <summary>
    /// 전투 계산 개선(Docs/설계/172번)의 결과 대조. 같은 배치·같은 난수로 기존 방식과 새 방식을 끝까지 돌려, 모든 틱에서 전 유닛의 위치·체력·상태가 비트까지 같은지 본다.
    /// 배틀 테스트 규칙을 쓰는 이유: 전투 반복 실행기는 고용 캐릭터 수만큼만 아군을 둘 수 있어 200 대 200을 만들지 못한다. 완료는 결과 파일이 생긴 것으로 안다.
    /// </summary>
    public static class BattleOptimizationComparison
    {
        private const string MenuPath = "Tools/Game/Debug/Battle Optimization/Compare Battle Results";
        private const double SliceSeconds = 0.25;
        private const float MaxBattleSeconds = 120f;
        private static readonly string[] AllyKinds = { "ShieldBearer", "Warrior", "Archer" };
        private static readonly string[] EnemyKinds = { "Marauder", "Monster", "Adversary" };

        private static IEnumerator<bool> running;

        public static string ResultPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../BattleBatch/optimization.md"));

        private readonly struct Case
        {
            public readonly string Name;
            public readonly int PerSide;
            public readonly int Seed;
            public readonly string Recognition;
            public readonly string Radius;

            public Case(int perSide, int seed, string recognition, string radius)
            {
                PerSide = perSide;
                Seed = seed;
                Recognition = recognition;
                Radius = radius;
                Name = $"{perSide} 대 {perSide}, {recognition}/{radius}, 시작값 {seed}";
            }
        }

        [MenuItem(MenuPath)]
        public static void Run()
        {
            if (running != null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                UnityEngine.Debug.LogWarning("전투 결과 대조를 시작하지 않았다 - 이미 진행 중이거나 Play 중이다.");
                return;
            }
            File.Delete(ResultPath);
            running = CompareAll();
            EditorApplication.update += Step;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
        }

        private static void Step()
        {
            var sliceEnd = EditorApplication.timeSinceStartup + SliceSeconds;
            try
            {
                while (EditorApplication.timeSinceStartup < sliceEnd)
                {
                    if (running.MoveNext()) continue;
                    Stop();
                    return;
                }
            }
            catch (Exception exception)
            {
                Stop();
                File.WriteAllText(ResultPath, $"실패: {exception}");
            }
        }

        private static void Stop()
        {
            running?.Dispose(); // 스위치·난수를 되돌리고 임시 오브젝트를 지운다.
            running = null;
            EditorApplication.update -= Step;
            AssemblyReloadEvents.beforeAssemblyReload -= Stop;
        }

        private static IEnumerator<bool> CompareAll()
        {
            var switches = (BattleOptimization.Recognition, BattleOptimization.MoraleWave);
            var text = new StringBuilder("# 전투 계산 개선 결과 대조\n\n| 조건 | 결과 | 틱 수 | 생존(아군/적) | 기존 틱 평균 | 새 틱 평균 |\n|---|---|---|---|---|---|\n");
            try
            {
                foreach (var testCase in Cases())
                {
                    var before = new List<ulong>();
                    var after = new List<ulong>();
                    var beforeRun = new BattleRun();
                    var afterRun = new BattleRun();
                    foreach (var step in Simulate(testCase, false, before, beforeRun)) yield return step;
                    foreach (var step in Simulate(testCase, true, after, afterRun)) yield return step;
                    var same = FirstDifference(before, after);
                    text.AppendLine($"| {testCase.Name} | {(same < 0 ? "모든 틱 일치" : $"**{same}번째 틱부터 다름**")} | {before.Count} / {after.Count} | {beforeRun.Survivors} / {afterRun.Survivors} | {beforeRun.Average:F2}ms | {afterRun.Average:F2}ms |");
                }
                Directory.CreateDirectory(Path.GetDirectoryName(ResultPath)!);
                File.WriteAllText(ResultPath, text.ToString());
            }
            finally
            {
                (BattleOptimization.Recognition, BattleOptimization.MoraleWave) = switches;
            }
        }

        // 인식 방식마다 갱신 경로가 다르다 - 시간으로 한꺼번에 알게 되는 경우와 가까워지거나 맞아서 하나씩 알게 되는 경우를 모두 본다.
        private static IEnumerable<Case> Cases()
        {
            for (var seed = 1; seed <= 4; seed++)
            {
                yield return new Case(10, seed, "OneSecondDelay", "FieldWide");
                yield return new Case(30, seed, "ProximityOrHit", "FormationHold");
                yield return new Case(30, seed, "FiveSecondOrProximity", "TripWide");
            }
            yield return new Case(100, 1, "ProximityOrHit", "TripWide");
            yield return new Case(200, 1, "OneSecondDelay", "TripWide");
        }

        private static int FirstDifference(List<ulong> a, List<ulong> b)
        {
            for (var i = 0; i < Math.Min(a.Count, b.Count); i++) if (a[i] != b[i]) return i;
            return a.Count == b.Count ? -1 : Math.Min(a.Count, b.Count);
        }

        private sealed class BattleRun
        {
            public double TotalMs;
            public int Ticks;
            public string Survivors;
            public double Average => Ticks == 0 ? 0 : TotalMs / Ticks;
        }

        private static IEnumerable<bool> Simulate(Case testCase, bool optimized, List<ulong> hashes, BattleRun run)
        {
            var previousRandom = UnityEngine.Random.state;
            var host = new GameObject("BattleOptimizationComparison") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                BattleOptimization.Recognition = BattleOptimization.MoraleWave = optimized;
                var rule = CreateRule(host, testCase);
                BattleSimulationLoop simulation = null;
                rule.OnSimulationBuilt += built => simulation = built;
                UnityEngine.Random.InitState(testCase.Seed);
                rule.Evaluate(_ => { });
                var random = UnityEngine.Random.state;
                var watch = new Stopwatch();
                var maxTicks = Mathf.CeilToInt(MaxBattleSeconds / BattleTickClock.TickSeconds);
                while (!simulation.IsEnemyWiped && !simulation.IsAllyWiped && run.Ticks < maxTicks)
                {
                    // 에디터 갱신 사이에 다른 코드가 전역 난수를 쓸 수 있어 틱마다 이어받는다.
                    UnityEngine.Random.state = random;
                    watch.Restart();
                    simulation.Tick(BattleTickClock.TickSeconds);
                    run.TotalMs += watch.Elapsed.TotalMilliseconds;
                    random = UnityEngine.Random.state;
                    run.Ticks++;
                    hashes.Add(Hash(simulation));
                    yield return true;
                }
                run.Survivors = $"{CountAlive(simulation.Allies)}/{CountAlive(simulation.Enemies)}";
            }
            finally
            {
                UnityEngine.Random.state = previousRandom;
                Object.DestroyImmediate(host);
            }
        }

        private static BattleTestSimulationRule CreateRule(GameObject host, Case testCase)
        {
            var tactics = host.AddComponent<InMemoryTacticsRepository>();
            SetFields(tactics, ("catalog", TableAssetPaths.RoleGroupTacticsCatalog), ("partyPolicyCatalog", TableAssetPaths.PartyPolicyCatalog));
            var party = tactics.GetPartySettings();
            tactics.SetPartySettings(new PartyTacticsSettings(testCase.Recognition, testCase.Radius, party.Pursuit));

            var rule = host.AddComponent<BattleTestSimulationRule>();
            SetFields(rule, ("characterStatsTable", TableAssetPaths.CharacterStatsTable), ("roleGroupMap", TableAssetPaths.MercenaryRoleGroupMap),
                ("enemyStatsTable", TableAssetPaths.EnemyStatsTable), ("enemyEncounterCompositionTable", TableAssetPaths.EnemyEncounterCompositionTable));
            typeof(BattleTestSimulationRule).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(rule, null);
            // 타격 시점을 공격 그림에서 읽는다 - 빼면 즉시 피해가 되어 실제 전투와 달라진다.
            rule.SetUnitVisualReader(new UnitArtSource(UnitAnimationExporter.LoadLibrary()));
            rule.SetTacticsReader(tactics);

            var columns = Mathf.CeilToInt(Mathf.Sqrt(testCase.PerSide * 2f));
            rule.FieldLayout.ColumnCount = rule.FieldLayout.RowCount = Mathf.Max(rule.FieldLayout.ColumnCount, columns * 2);
            for (var i = 0; i < testCase.PerSide; i++)
            {
                var x = (i % columns - (columns - 1) * 0.5f) * 1.2f;
                var y = 2f + i / columns * 1.2f;
                rule.Spawn(BattleTestUnitKind.Ally(AllyKinds[i % AllyKinds.Length]), new Vector2(x, -y));
                rule.Spawn(BattleTestUnitKind.Enemy(EnemyKinds[(i + testCase.Seed) % EnemyKinds.Length]), new Vector2(x, y));
            }
            return rule;
        }

        private static ulong Hash(BattleSimulationLoop simulation)
        {
            var hash = 14695981039346656037UL;
            foreach (var unit in simulation.Allies) Add(ref hash, unit);
            foreach (var unit in simulation.Enemies) Add(ref hash, unit);
            return hash;
        }

        private static void Add(ref ulong hash, IBattleCombatant unit)
        {
            var position = unit.Position;
            Mix(ref hash, BitConverter.SingleToInt32Bits(position.x));
            Mix(ref hash, BitConverter.SingleToInt32Bits(position.y));
            Mix(ref hash, BitConverter.SingleToInt32Bits(unit.CurrentHp));
            Mix(ref hash, (unit.IsAlive ? 1 : 0) | (unit.IsFleeing ? 2 : 0));
        }

        private static void Mix(ref ulong hash, int value) => hash = (hash ^ (uint)value) * 1099511628211UL;

        private static int CountAlive(IReadOnlyList<IBattleCombatant> units)
        {
            var count = 0;
            foreach (var unit in units) if (unit.IsAlive) count++;
            return count;
        }

        private static void SetFields(Object target, params (string Name, string AssetPath)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (name, path) in fields)
            {
                var asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset == null) throw new InvalidOperationException($"테이블 자산이 없다: {path}");
                so.FindProperty(name).objectReferenceValue = asset;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
