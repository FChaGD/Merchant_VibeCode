using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 전투 성능 개선(Docs/설계/172번) - 새 방식이 기존 방식과 같은 결과를 내는지 무작위 상황으로 비교한다. 전투 전체의 대조는 에디터 메뉴
    /// Battle Optimization/Compare Battle Results가 맡고, 여기서는 그 대조에 나오지 않는 중간 합류·목록 밖 공격자까지 본다.
    /// </summary>
    public class BattleOptimizationTests
    {
        private readonly bool recognition = BattleOptimization.Recognition;
        private readonly bool moraleWave = BattleOptimization.MoraleWave;
        private readonly bool tickLimit = BattleOptimization.TickLimit;

        [TearDown]
        public void TearDown()
        {
            BattleOptimization.Recognition = recognition;
            BattleOptimization.MoraleWave = moraleWave;
            BattleOptimization.TickLimit = tickLimit;
        }

        [Test]
        public void Recognition_SameListAndOrder_AsOldWay([Values("OneSecondDelay", "FiveSecondOrProximity", "ProximityOrHit")] string type, [NUnit.Framework.Range(1, 5)] int seed)
        {
            var random = new System.Random(seed);
            BattleOptimization.Recognition = false;
            var before = EnemyRecognitionTrackerFactory.Create(type);
            BattleOptimization.Recognition = true;
            var after = EnemyRecognitionTrackerFactory.Create(type);
            var zone = new StandardActivityRadiusZone(5f);
            var enemies = Enumerable.Range(0, 30).Select(_ => RandomUnit(random)).ToList<IBattleCombatant>();
            var outsider = RandomUnit(random);
            var maxCount = 0;

            for (var tick = 0; tick < 500; tick++)
            {
                foreach (var enemy in enemies.Cast<FakeUnit>())
                {
                    enemy.Position += new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 0.4f;
                    if (random.Next(1500) == 0) enemy.IsAlive = false;
                }
                if (random.Next(40) == 0) enemies.Add(RandomUnit(random));
                if (random.Next(15) == 0)
                {
                    var attacker = random.Next(20) == 0 ? outsider : enemies[random.Next(enemies.Count)];
                    before.NotifyAttackedBy(attacker);
                    after.NotifyAttackedBy(attacker);
                }

                var expected = before.TickAndGetRecognized(1f / 60f, enemies, zone);
                var actual = after.TickAndGetRecognized(1f / 60f, enemies, zone);
                Assert.IsTrue(expected.SequenceEqual(actual), $"{tick}번째 틱의 목록이 다르다");
                Assert.IsTrue(before.RecognizedSnapshot.SequenceEqual(after.RecognizedSnapshot), $"{tick}번째 틱의 누적 목록이 다르다");
                maxCount = Mathf.Max(maxCount, actual.Count);
            }
            Assert.Greater(maxCount, 10, "인식이 충분히 일어나야 의미 있는 비교다");
        }

        [Test]
        public void Recognition_DifferentList_StartsOver_KeepingKnownEnemies()
        {
            BattleOptimization.Recognition = true;
            var tracker = EnemyRecognitionTrackerFactory.Create("OneSecondDelay");
            var zone = new StandardActivityRadiusZone(5f);
            var first = new FakeUnit();
            var second = new FakeUnit();
            tracker.TickAndGetRecognized(2f, new IDamageable[] { first }, zone);
            CollectionAssert.AreEqual(new[] { first }, tracker.TickAndGetRecognized(0.1f, new IDamageable[] { second, first }, zone));
        }

        [Test]
        public void MoraleWave_SameDeliveries_AsOldWay([NUnit.Framework.Range(1, 5)] int seed)
        {
            BattleOptimization.MoraleWave = false;
            var before = Deliveries(seed);
            BattleOptimization.MoraleWave = true;
            var after = Deliveries(seed);
            Assert.Greater(before.Count, 100, "파동이 충분히 닿아야 의미 있는 비교다");
            CollectionAssert.AreEqual(before, after);
        }

        // 도주 판정이 난수를 쓰므로 누가 받았는지뿐 아니라 받은 순서까지 같아야 한다.
        private static List<string> Deliveries(int seed)
        {
            var random = new System.Random(seed);
            var waves = new MoraleWaveCoordinator(20f);
            var log = new List<string>();
            var units = Enumerable.Range(0, 40).Select(_ => RandomUnit(random)).ToList<IBattleCombatant>();
            for (var i = 0; i < units.Count; i++)
            {
                var index = i;
                ((FakeUnit)units[i]).OnWave = delta =>
                {
                    log.Add($"{index}:{delta}");
                    // 받은 유닛이 도주하며 새 파동을 만들거나 전장을 떠나는 경우.
                    if (log.Count % 50 == 0) waves.SpawnWave(units[index].Position, -15f);
                    if (log.Count % 170 == 0) ((FakeUnit)units[(index + 1) % units.Count]).IsAlive = false;
                };
            }
            for (var tick = 0; tick < 900; tick++)
            {
                foreach (var unit in units.Cast<FakeUnit>()) unit.Position += new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 0.2f;
                if (random.Next(20) == 0) waves.SpawnWave(units[random.Next(units.Count)].Position, random.Next(2) == 0 ? 4f : -10f);
                waves.Update(1f / 60f, units);
                log.Add($"파동 {waves.ActiveWaves.Count}");
            }
            return log;
        }

        [Test]
        public void TickLimit_FollowsTimeScale_WithinOldLimit()
        {
            BattleOptimization.TickLimit = true;
            Assert.AreEqual(BattleTickClock.NormalTicksPerFrame, BattleTickClock.LimitFor(1f));
            Assert.AreEqual(BattleTickClock.NormalTicksPerFrame * 3, BattleTickClock.LimitFor(3f));
            Assert.AreEqual(BattleTickClock.MaxTicksPerFrame, BattleTickClock.LimitFor(60f));
            BattleOptimization.TickLimit = false;
            Assert.AreEqual(BattleTickClock.MaxTicksPerFrame, BattleTickClock.LimitFor(1f));
        }

        [Test]
        public void Clock_NormalLimit_KeepsRealSpeedAt15Fps_AndDropsBelow()
        {
            Assert.That(TicksInOneSecond(15), Is.InRange(59, 60));
            Assert.That(TicksInOneSecond(10), Is.InRange(39, 40));
        }

        private static int TicksInOneSecond(int fps)
        {
            var clock = new BattleTickClock();
            for (var i = 0; i < fps; i++) clock.Run(1f / fps, () => true, BattleTickClock.NormalTicksPerFrame);
            return clock.TickCount;
        }

        private static FakeUnit RandomUnit(System.Random random) =>
            new() { Position = new Vector2((float)random.NextDouble() * 24f - 12f, (float)random.NextDouble() * 24f - 12f) };

        private sealed class FakeUnit : IBattleCombatant
        {
            public Action<float> OnWave;
            public Vector2 Position { get; set; }
            public bool IsAlive { get; set; } = true;
            public float Defense => 0f;
            public float MaxHp => 1f;
            public float CurrentHp => 1f;
            public float Attack => 0f;
            public float Range => 0f;
            public Sprite Icon => null;
            public bool IsAlly => false;
            public Vector2 PreviousPosition => Position;
            public bool IsFleeing => false;
            public Vector2 FleeVelocity => Vector2.zero;
            public UnitCombatArt Art => default;
            public bool IsRanged => false;
            public IDamageable CurrentTarget => null;
            public string RoleGroup => null;
            public string Positioning => null;
            public IReadOnlyCollection<IDamageable> RecognizedEnemies => Array.Empty<IDamageable>();
            public bool IsHealer => false;
            public Vector2? DebugMoveTarget => null;
#pragma warning disable 67
            public event Action OnDied;
            public event Action<float> OnDamaged;
            public event Action OnFled;
            public event Action<IDamageable> OnAttacked;
            public event Action<IDamageable> OnAttackStarted;
            public event Action OnAttackCanceled;
#pragma warning restore 67
            public void CapturePreviousPosition() { }
            public void TakeDamage(float amount, IBattleCombatant attacker) { }
            public void ReceiveMoraleWave(float delta) => OnWave?.Invoke(delta);
            public void NotifyKilledEnemy() { }
            public void ReceiveHeal(float amount) { }
            public void Tick(float deltaTime, IReadOnlyList<IDamageable> targets, IReadOnlyList<IBattleCombatant> sameSideUnits) { }
        }
    }
}
