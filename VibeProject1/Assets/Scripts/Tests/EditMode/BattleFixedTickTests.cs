using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 전투 고정 틱(설계 162 §8) - 화면 프레임이 달라도 전투 결과와 합류 시점이 같아야 한다. 진행부는 실제 상행 전투 규칙으로 본다.
    /// </summary>
    public class BattleFixedTickTests
    {
        private const float Tick = BattleTickClock.TickSeconds;

        // ===== 시계 =====

        private static int Run(BattleTickClock clock, float elapsed)
        {
            var count = 0;
            clock.Run(elapsed, () => { count++; return true; });
            return count;
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void Clock_SameTime_SameTicks_AtAnyFrameRate(int fps)
        {
            var clock = new BattleTickClock();
            for (var i = 0; i < fps * 5; i++)
            {
                Run(clock, 1f / fps);
                Assert.That(clock.Alpha, Is.InRange(0f, 1f));
            }
            Assert.That(clock.TickCount, Is.InRange(299, 301), "5초 = 300틱");
        }

        [Test]
        public void Clock_LongFrame_RunsAtMostLimit_AndDropsTheRest()
        {
            var clock = new BattleTickClock();
            Assert.That(Run(clock, 10f), Is.InRange(BattleTickClock.MaxTicksPerFrame - 1, BattleTickClock.MaxTicksPerFrame));
            Assert.That(Run(clock, 0f), Is.LessThanOrEqualTo(1), "버린 시간을 다음 프레임에 따라잡지 않는다");
        }

        [Test]
        public void Clock_ZeroElapsed_ChangesNothing()
        {
            var clock = new BattleTickClock();
            Run(clock, Tick * 1.5f);
            Assert.AreEqual(0.5f, clock.Alpha, 1e-3f);
            Assert.AreEqual(0, Run(clock, 0f));
            Assert.AreEqual(0.5f, clock.Alpha, 1e-3f);
            Assert.AreEqual(1, clock.TickCount);
        }

        [Test]
        public void Clock_StopsWhenTickReturnsFalse()
        {
            var clock = new BattleTickClock();
            var count = 0;
            clock.Run(Tick * 5.5f, () => { count++; return count < 2; });
            Assert.AreEqual(2, count);
        }

        // ===== 직전 위치 =====

        private static BattleCharacterUnit Unit(float x, bool isAlly) =>
            new(new Vector2(x, 0f), isAlly, new BattleUnitStats(1000f, 1f, 0f, 3f, 1f, 1.5f, 0f), new PlaceholderDamageFormula(), new PartyMorale(),
                new MoraleWaveCoordinator(0f), new LinearScanUnitSpatialQuery(), 50f);

        private static BattleSimulationLoop Loop(IBattleCombatant ally, IBattleCombatant enemy, BattleProjectileSystem projectiles = null)
        {
            var frontline = new FrontlineFormationCoordinator(50f, "HuntToKill");
            return new BattleSimulationLoop(new List<IBattleCombatant> { ally }, new List<IBattleCombatant> { enemy }, new List<BattleProtectedUnit>(), 60f, 70f,
                frontline, new RangedSurroundCoordinator(50f, frontline), new MoraleWaveCoordinator(0f), new MoraleWaveCoordinator(0f), projectiles: projectiles);
        }

        [Test]
        public void PreviousPosition_IsTickStart_AndSettlesAfterCombatEnds()
        {
            var ally = Unit(0f, true);
            var loop = Loop(ally, Unit(20f, false));
            Assert.AreEqual(ally.Position, ally.PreviousPosition, "생성 직후");
            loop.Tick(Tick);
            var first = ally.Position;
            Assert.AreEqual(Vector2.zero, ally.PreviousPosition);
            Assert.Greater(first.x, 0f);
            loop.Tick(Tick);
            Assert.AreEqual(first, ally.PreviousPosition);

            loop.EndCombat();
            var last = ally.Position;
            loop.Tick(Tick);
            Assert.AreEqual(last, ally.Position);
            Assert.AreEqual(last, ally.PreviousPosition, "남으면 멈춘 유닛이 두 위치 사이를 떤다");
        }

        [Test]
        public void AdditionalUnit_StartsWithSamePreviousPosition()
        {
            var loop = Loop(Unit(0f, true), Unit(20f, false));
            loop.Tick(Tick);
            var joined = Unit(5f, true);
            loop.RegisterAdditionalUnit(joined, isAlly: true);
            Assert.AreEqual(joined.Position, joined.PreviousPosition);
        }

        [Test]
        public void Projectile_KeepsPreviousPositionAndProgress()
        {
            var system = new BattleProjectileSystem(new PlaceholderDamageFormula());
            BattleProjectile projectile = null;
            system.OnLaunched += p => projectile = p;
            system.Launch(Unit(0f, true), Unit(10f, false), 1f);
            system.Tick(Tick);
            Assert.AreEqual(Vector2.zero, projectile.PreviousPosition);
            Assert.AreEqual(0f, projectile.PreviousProgress);
            var (position, progress) = (projectile.Position, projectile.Progress);
            system.Tick(Tick);
            Assert.AreEqual(position, projectile.PreviousPosition);
            Assert.AreEqual(progress, projectile.PreviousProgress);
        }

        // ===== 화살 뷰 =====

        private static void LateUpdate(BattleProjectileView view) =>
            typeof(BattleProjectileView).GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(view, null);

        [Test]
        public void ProjectileView_DrawsToArrival_ThenReturnsOnNextTick_EvenIfProjectileIsReused()
        {
            host = new GameObject("Arrow", typeof(SpriteRenderer), typeof(BattleProjectileView));
            var view = host.GetComponent<BattleProjectileView>();
            var clock = new BattleTickClock();
            var system = new BattleProjectileSystem(new PlaceholderDamageFormula());
            var shooter = Unit(0f, true);
            BattleProjectileView returned = null;
            var launches = 0;
            system.OnLaunched += p => { if (launches++ == 0) view.Bind(p, null, false, true, clock); };
            system.OnFinished += (_, _) => { if (returned == null && launches == 1) view.FinishOnNextTick(v => returned = v); };
            system.Launch(shooter, Unit(0.1f, false), 1f);

            clock.Run(Tick * 1.5f, () => { system.Tick(10f); return true; });
            LateUpdate(view);
            Assert.IsNull(returned, "도착한 틱에는 남아 있다");
            Assert.AreEqual(0.05f, view.transform.position.x, 1e-3f, "직전 위치와 도착점의 중간");

            system.Launch(Unit(50f, true), Unit(60f, false), 1f); // 같은 투사체 객체를 재사용
            LateUpdate(view);
            Assert.AreEqual(0.05f, view.transform.position.x, 1e-3f, "재사용된 객체를 읽지 않는다");

            clock.Run(Tick, () => true);
            LateUpdate(view);
            Assert.AreSame(view, returned);
        }

        private sealed class FakeEvents : IBattleSimulationEvents
        {
            public event Action<BattleSimulationLoop> OnSimulationBuilt;
            public event Action<IBattleCombatant> OnAllySpawnedMidBattle { add { } remove { } }
            public event Action<IReadOnlyList<PendingReinforcementInfo>> OnPendingReinforcementsChanged { add { } remove { } }
            public void Build(BattleSimulationLoop loop) => OnSimulationBuilt?.Invoke(loop);
        }

        [Test]
        public void Presenter_ClearAll_ReturnsArrowStillShowingArrival()
        {
            host = new GameObject("Container");
            var events = new FakeEvents();
            var presenter = new BattleViewPresenter();
            presenter.Bind(events);
            presenter.RebindViews(host.transform, host.transform, null, null, null, null, null);
            var projectiles = new BattleProjectileSystem(new PlaceholderDamageFormula());
            var loop = Loop(Unit(0f, true), Unit(20f, false), projectiles);
            events.Build(loop);
            projectiles.Launch(loop.Allies[0], loop.Enemies[0], 1f);
            loop.Clock.Run(Tick * 1.5f, () => { projectiles.Tick(10f); return true; });
            var view = host.GetComponentsInChildren<BattleProjectileView>().Single();
            LateUpdate(view);
            Assert.IsTrue(view.gameObject.activeSelf, "도착 표시 중");

            presenter.ClearAll();
            Assert.IsFalse(view.gameObject.activeSelf);
            loop.Clock.Run(Tick, () => true);
            Assert.DoesNotThrow(() => LateUpdate(view));

            projectiles.Launch(loop.Allies[0], loop.Enemies[0], 1f);
            projectiles.Launch(loop.Allies[0], loop.Enemies[0], 1f);
            Assert.AreEqual(2, host.GetComponentsInChildren<BattleProjectileView>().Length, "한 번만 반환돼 두 화살이 같은 뷰를 쓰지 않는다");
        }

        // ===== 실제 전투 규칙 =====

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
            public event Action RosterChanged { add { } remove { } }
        }

        private sealed class Resolver : IDependencyResolver, IDependencyRegistrar
        {
            private readonly Dictionary<Type, object> items = new();
            public void Register<T>(T instance) where T : class => items[typeof(T)] = instance;
            public T Resolve<T>() where T : class => (T)items[typeof(T)];
            public bool TryResolve<T>(out T instance) where T : class
            {
                instance = items.TryGetValue(typeof(T), out var found) ? (T)found : null;
                return instance != null;
            }
        }

        private GameObject host;
        private LiveBattleSimulationRule rule;
        private InMemoryFieldFormationActivityRepository activities;
        private BattleSimulationLoop simulation;
        private UnityEngine.Random.State randomState;

        [SetUp]
        public void SetUp() => randomState = UnityEngine.Random.state;

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Random.state = randomState;
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
            simulation = null;
        }

        private static T Load<T>(string path) where T : ScriptableObject => AssetDatabase.LoadAssetAtPath<T>(path);

        // 전사 2명이 배치돼 있고 전사 1명이 배치 중(3초)인 채 습격받은 상황.
        private void BuildRule()
        {
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
            var stats = Load<CharacterStatsTableAsset>(TableAssetPaths.CharacterStatsTable);
            var services = new Resolver();
            var roster = new Roster();
            for (var i = 1; i <= 3; i++) roster.Units.Add(new Merc($"Warrior0{i}", "Warrior"));
            services.Register<ICaravanRosterProvider>(roster);

            host = new GameObject("FixedTickBattle");
            var formation = host.AddComponent<InMemoryFormationRepository>();
            services.Register<IFormationRepository>(formation);
            var layout = FormationLayout.CreateDefault();
            layout.SetUnitId(layout.AnchorSlotIndex, "Warrior01");
            layout.SetUnitId(layout.AnchorSlotIndex + 1, "Warrior02");
            formation.Apply(layout);
            activities = host.AddComponent<InMemoryFieldFormationActivityRepository>();
            activities.RegisterSelf(services);
            activities.ResolveDependencies(services);
            activities.BeginAdd("Warrior03", layout.AnchorSlotIndex - 1, FormationTiming.CharacterAddSeconds);

            rule = host.AddComponent<LiveBattleSimulationRule>();
            var so = new SerializedObject(rule);
            so.FindProperty("characterStatsTable").objectReferenceValue = stats;
            so.FindProperty("roleGroupMap").objectReferenceValue = Load<MercenaryRoleGroupMapAsset>(TableAssetPaths.MercenaryRoleGroupMap);
            so.FindProperty("enemyStatsTable").objectReferenceValue = Load<EnemyStatsTableAsset>(TableAssetPaths.EnemyStatsTable);
            so.FindProperty("enemyEncounterCompositionTable").objectReferenceValue = Load<EnemyEncounterCompositionTableAsset>(TableAssetPaths.EnemyEncounterCompositionTable);
            so.ApplyModifiedPropertiesWithoutUndo();
            typeof(LiveBattleSimulationRule).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(rule, null);
            host.AddComponent<PlaceholderDefeatConsequenceRule>();
            host.AddComponent<BattleManager>().ResolveDependencies(services);
            rule.OnSimulationBuilt += built => simulation = built;
        }

        private string Fight(Func<int, float> frame)
        {
            BuildRule();
            UnityEngine.Random.InitState(1234);
            var joinedTick = -1;
            string summary = null;
            rule.OnAllySpawnedMidBattle += _ => joinedTick = simulation.Clock.TickCount;
            rule.Evaluate(r => summary = $"{r.Outcome} tick {simulation.Clock.TickCount} " +
                string.Join(" ", simulation.Allies.Concat(simulation.Enemies).Select(u => $"{u.Position.x:R},{u.Position.y:R},{u.CurrentHp:R}")));
            rule.ResumeSimulation();
            for (var i = 0; i < 100000 && summary == null; i++) rule.AdvanceFrame(frame(i));
            Assert.IsNotNull(summary, "전투가 끝났다");
            Assert.That(joinedTick, Is.InRange(179, 181), "3초 = 180틱에 합류");
            return $"{summary} joined {joinedTick}";
        }

        [Test]
        public void Rule_SameResult_AtAnyFrameRate()
        {
            var expected = Fight(_ => 1f / 60f);
            Assert.AreEqual(expected, Fight(_ => 1f / 30f), "30fps");
            Assert.AreEqual(expected, Fight(_ => 1f / 144f), "144fps");
            Assert.AreEqual(expected, Fight(i => i % 7 == 0 ? 0.2f : 0.003f + 0.004f * (i % 5)), "흔들리는 프레임");
            Assert.AreEqual(expected, Fight(_ => 1f), "60배속(한 프레임 최대 틱)");
        }

        [Test]
        public void Rule_ResultInsideMultiTickFrame_ReportsOnce_EvenIfStoppedByCallback([Values(true, false)] bool stop)
        {
            BuildRule();
            var reports = 0;
            rule.Evaluate(_ => { reports++; if (stop) rule.StopSimulation(); });
            foreach (var enemy in new List<IBattleCombatant>(simulation.Enemies)) enemy.TakeDamage(99999f, simulation.Allies[0]);
            rule.ResumeSimulation();
            rule.AdvanceFrame(Tick * 10.5f);
            rule.AdvanceFrame(Tick * 10f);
            Assert.AreEqual(1, reports);
            Assert.AreEqual(stop ? 1 : 20, simulation.Clock.TickCount, "정지하면 남은 틱을 돌리지 않는다");
        }

        [Test]
        public void JoinTimer_RunsOnlyDuringCombat_AndMoveStaysPaused()
        {
            BuildRule();
            activities.BeginMove("Warrior02", 0, 1, new[] { 0, 1 }, 1f);
            activities.TryGetActivity("Warrior03", out var adding);
            activities.TryGetActivity("Warrior02", out var moving);
            rule.Evaluate(_ => { });
            rule.AdvanceFrame(Tick * 10f);
            Assert.AreEqual(0f, adding.ElapsedSeconds, "화면이 걷히기 전에는 흐르지 않는다");

            rule.ResumeSimulation();
            Assert.IsTrue(adding.IsPaused, "프레임 갱신이 함께 진행시키지 않는다");
            rule.AdvanceFrame(Tick * 10.5f);
            Assert.AreEqual(Tick * 10f, adding.ElapsedSeconds, 1e-4f);
            Assert.AreEqual(0f, moving.ElapsedSeconds);

            foreach (var enemy in new List<IBattleCombatant>(simulation.Enemies)) enemy.TakeDamage(99999f, simulation.Allies[0]);
            rule.AdvanceFrame(Tick);
            var atEnd = adding.ElapsedSeconds;
            rule.AdvanceFrame(Tick * 10f);
            Assert.AreEqual(atEnd, adding.ElapsedSeconds, "결과 확정 뒤에는 멈춘다");
        }
    }
}
