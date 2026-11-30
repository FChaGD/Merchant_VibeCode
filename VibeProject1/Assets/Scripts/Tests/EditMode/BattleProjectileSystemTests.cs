using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 설계 128 - 원거리 투사체. 속도 = 사거리 ÷ 0.4초, 대상 유도, 도착 시 피해(공격력 = 발사 시점, 방어력 = 도착 시점),
    /// 비행 중 대상 사망·디스폰은 마지막 위치까지 날아가 피해 없이 소멸, 도주 중(살아 있음)은 피해, 발사자 사망 후에도 도착 피해.
    /// 원거리 유닛의 타격 해소(발사 / 즉시 피해)도 함께 본다.
    /// </summary>
    public class BattleProjectileSystemTests
    {
        private sealed class FakeTarget : IDamageable
        {
            public Vector2 Position { get; set; }
            public bool IsAlive { get; set; } = true;
            public float Defense { get; set; }
            public float MaxHp => 1000f;
            public float CurrentHp => MaxHp - DamageTaken;
            public float Attack => 0f;
            public float Range => 0f;
            public Sprite Icon => null;
            public float DamageTaken { get; private set; }
            public int Hits { get; private set; }
            public event Action OnDied { add { } remove { } }
            public event Action<float> OnDamaged { add { } remove { } }
            public void TakeDamage(float amount, IBattleCombatant attacker) { DamageTaken += amount; Hits++; }
        }

        private static BattleCharacterUnit Shooter(float range = 6f, float attack = 10f, Vector2 position = default, IProjectileLauncher launcher = null) =>
            new(position, isAlly: true, new BattleUnitStats(100f, attack, 0f, 3f, 1f, range, 0f), new PlaceholderDamageFormula(),
                new PartyMorale(), new MoraleWaveCoordinator(0f), new LinearScanUnitSpatialQuery(), 0f, projectileLauncher: launcher);

        private static BattleProjectileSystem System() => new(new PlaceholderDamageFormula());

        [Test]
        public void Tuning_RangedThresholdAndSpeed()
        {
            Assert.IsFalse(ProjectileTuning.IsRanged(2.5f), "기준값 자체는 근거리");
            Assert.IsTrue(ProjectileTuning.IsRanged(2.6f));
            Assert.AreEqual(15f, ProjectileTuning.SpeedFor(6f), 1e-4f, "궁수 6m → 15m/s");
        }

        [Test]
        public void Projectile_ArrivesAfterDistanceOverSpeed_ThenDamages()
        {
            var system = System();
            var target = new FakeTarget { Position = new Vector2(3f, 0f) };
            system.Launch(Shooter(), target, 10f);

            system.Tick(0.1f); // 1.5m 이동, 남은 1.5m
            Assert.AreEqual(0f, target.DamageTaken, "비행 중에는 피해 없음");
            system.Tick(0.1f); // 3m ÷ 15m/s = 0.2초에 도착
            Assert.AreEqual(10f, target.DamageTaken, 1e-4f);
            Assert.AreEqual(0, system.Active.Count);
        }

        [Test]
        public void Projectile_HomesOnMovingTarget()
        {
            var system = System();
            var target = new FakeTarget { Position = new Vector2(3f, 0f) };
            system.Launch(Shooter(), target, 10f);
            system.Tick(0.1f);
            target.Position = new Vector2(1.5f, 3f);
            system.Tick(0.1f);
            Assert.AreEqual(0f, target.DamageTaken, "대상이 움직이면 그만큼 더 날아간다");
            Assert.AreEqual(1f, system.Active[0].Direction.normalized.y, 0.01f, "새 위치(위쪽)를 향한다");
            for (var i = 0; i < 10 && system.Active.Count > 0; i++) system.Tick(0.1f);
            Assert.AreEqual(1, target.Hits);
        }

        [Test]
        public void TargetDiesMidFlight_FliesToLastPosition_NoDamage()
        {
            var system = System();
            var target = new FakeTarget { Position = new Vector2(3f, 0f) };
            BattleProjectile finished = null;
            var finishedHit = true;
            Vector2 finishedAt = default;
            system.OnFinished += (p, hit) => { finished = p; finishedHit = hit; finishedAt = p.Position; };
            system.Launch(Shooter(), target, 10f);

            system.Tick(0.1f);
            target.IsAlive = false;
            target.Position = new Vector2(-50f, 0f); // 사망 뒤 위치는 따라가지 않는다
            system.Tick(0.05f);
            Assert.IsNull(finished, "사망 즉시 사라지지 않고 마지막 위치까지 날아간다");
            system.Tick(0.1f);
            Assert.IsNotNull(finished);
            Assert.IsFalse(finishedHit);
            Assert.AreEqual(new Vector2(3f, 0f), finishedAt);
            Assert.AreEqual(0f, target.DamageTaken);
        }

        [Test]
        public void FleeingButAliveTarget_StillDamaged()
        {
            var system = System();
            // 도주 중이어도 디스폰 전까지 IsAlive = true(사용자 확정 - 디스폰만 전장 이탈).
            var target = new FakeTarget { Position = new Vector2(3f, 0f) };
            system.Launch(Shooter(), target, 10f);
            for (var i = 0; i < 4; i++)
            {
                target.Position += new Vector2(0.5f, 0f);
                system.Tick(0.1f);
            }
            Assert.AreEqual(1, target.Hits);
        }

        [Test]
        public void ShooterDiesMidFlight_StillDamagesOnArrival()
        {
            var system = System();
            var shooter = Shooter();
            var killer = Shooter();
            var target = new FakeTarget { Position = new Vector2(3f, 0f) };
            system.Launch(shooter, target, 10f);
            shooter.TakeDamage(1000f, killer);
            Assert.IsFalse(shooter.IsAlive);

            system.Tick(0.1f);
            system.Tick(0.1f);
            Assert.AreEqual(10f, target.DamageTaken, 1e-4f);
        }

        [Test]
        public void Damage_AttackAtLaunch_DefenseAtArrival()
        {
            var system = System();
            var target = new FakeTarget { Position = new Vector2(3f, 0f), Defense = 0f };
            system.Launch(Shooter(), target, 10f);
            target.Defense = 4f;
            system.Tick(0.3f);
            Assert.AreEqual(new PlaceholderDamageFormula().ComputeDamage(10f, 4f), target.DamageTaken, 1e-4f);
        }

        [Test]
        public void Events_LaunchedAndFinished_ProjectileReused()
        {
            var system = System();
            var launched = new List<BattleProjectile>();
            var finished = new List<(BattleProjectile, bool)>();
            system.OnLaunched += p => launched.Add(p);
            system.OnFinished += (p, hit) => finished.Add((p, hit));
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };

            system.Launch(Shooter(), target, 10f);
            system.Tick(0.5f);
            system.Launch(Shooter(), target, 10f);
            Assert.AreEqual(2, launched.Count);
            Assert.AreEqual(1, finished.Count);
            Assert.IsTrue(finished[0].Item2);
            Assert.AreSame(launched[0], launched[1], "소멸한 투사체를 다음 발사에 재사용");
        }

        [Test]
        public void SeveralProjectiles_FinishInSameTick()
        {
            var system = System();
            var a = new FakeTarget { Position = new Vector2(1f, 0f) };
            var b = new FakeTarget { Position = new Vector2(0f, 1f) };
            var far = new FakeTarget { Position = new Vector2(30f, 0f) };
            system.Launch(Shooter(), a, 10f);
            system.Launch(Shooter(), far, 10f);
            system.Launch(Shooter(), b, 10f);
            system.Tick(0.1f);
            Assert.AreEqual(1, a.Hits);
            Assert.AreEqual(1, b.Hits);
            Assert.AreEqual(0, far.Hits);
            Assert.AreEqual(1, system.Active.Count, "먼 화살만 남는다");
        }

        // ===== 유닛 타격 해소(설계 128 §5.3) =====

        private static void TickUntilAttack(BattleCharacterUnit unit, IDamageable target)
        {
            var targets = new List<IDamageable> { target };
            // 공격 간격(1초)보다 짧게 - 표적 선정 틱을 지나 한 번만 공격한다. 투사체 시스템은 여기서 돌리지 않는다(발사 여부만 본다).
            for (var i = 0; i < 5; i++) unit.Tick(0.05f, targets, Array.Empty<IBattleCombatant>());
        }

        [Test]
        public void RangedUnitWithLauncher_LaunchesInsteadOfImmediateDamage()
        {
            var system = System();
            var unit = Shooter(launcher: system);
            var attacked = 0;
            unit.OnAttacked += _ => attacked++;
            var target = new FakeTarget { Position = new Vector2(3f, 0f) };

            TickUntilAttack(unit, target);
            Assert.AreEqual(0f, target.DamageTaken, "즉시 피해 없음");
            Assert.AreEqual(1, system.Active.Count);
            Assert.AreEqual(1, attacked, "OnAttacked는 발사 시점");
            Assert.IsTrue(unit.IsRanged);
        }

        [Test]
        public void RangedUnitWithoutLauncher_ImmediateDamage()
        {
            var unit = Shooter();
            var target = new FakeTarget { Position = new Vector2(3f, 0f) };
            TickUntilAttack(unit, target);
            Assert.AreEqual(10f, target.DamageTaken, 1e-4f, "배치 미리보기·기존 테스트 경로");
        }

        [Test]
        public void MeleeUnitWithLauncher_ImmediateDamage()
        {
            var system = System();
            var unit = Shooter(range: 1.5f, launcher: system);
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };
            TickUntilAttack(unit, target);
            Assert.AreEqual(10f, target.DamageTaken, 1e-4f);
            Assert.AreEqual(0, system.Active.Count);
            Assert.IsFalse(unit.IsRanged);
        }
    
        // ===== 결과 확정 뒤(설계 128 검진 후속) - 캐릭터 행동 정지·피해 없음, 투사체는 끝까지 날아가 사라짐 =====

        [Test]
        public void DamageDisabled_ProjectileFinishesWithoutDamage()
        {
            var system = System();
            var target = new FakeTarget { Position = new Vector2(3f, 0f) };
            var finishedHit = true;
            system.OnFinished += (_, hit) => finishedHit = hit;
            system.Launch(Shooter(), target, 10f);
            system.DisableDamage();
            system.Tick(0.3f);
            Assert.AreEqual(0, system.Active.Count, "그래도 날아가 사라진다");
            Assert.IsFalse(finishedHit);
            Assert.AreEqual(0f, target.DamageTaken);
        }

        [Test]
        public void LoopEndCombat_StopsUnits_KeepsProjectilesFlyingWithoutDamage()
        {
            var system = System();
            var archer = Shooter(launcher: system);
            var enemy = new BattleCharacterUnit(new Vector2(5f, 0f), isAlly: false, new BattleUnitStats(100f, 10f, 0f, 3f, 1f, 1.5f, 0f), new PlaceholderDamageFormula(),
                new PartyMorale(), new MoraleWaveCoordinator(0f), new LinearScanUnitSpatialQuery(), 0f);
            var frontline = new FrontlineFormationCoordinator(10f, "OffensiveJudgment");
            var loop = new BattleSimulationLoop(new List<IBattleCombatant> { archer }, new List<IBattleCombatant> { enemy }, new List<BattleProtectedUnit>(),
                20f, 25f, frontline, new RangedSurroundCoordinator(10f, frontline), new MoraleWaveCoordinator(20f), new MoraleWaveCoordinator(20f), projectiles: system);

            for (var i = 0; i < 20 && system.Active.Count == 0; i++) loop.Tick(0.02f);
            Assert.AreEqual(1, system.Active.Count, "궁수가 쏜 화살이 비행 중");

            loop.EndCombat();
            var enemyPosition = enemy.Position;
            var archerPosition = archer.Position;
            var hp = enemy.CurrentHp;
            for (var i = 0; i < 50; i++) loop.Tick(0.02f);

            Assert.AreEqual(enemyPosition, enemy.Position, "결과 확정 뒤 이동 정지");
            Assert.AreEqual(archerPosition, archer.Position);
            Assert.AreEqual(hp, enemy.CurrentHp, "피해 없음");
            Assert.AreEqual(0, system.Active.Count, "화살은 끝까지 날아가 사라진다");
        }
    }
}
