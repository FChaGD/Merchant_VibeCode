using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>치유사 전투 동작·사망 불가(기획 156). 실제 조립부(UnitTacticsBehaviorsFactory)를 거쳐 데이터 Id가 동작까지 이어지는지 본다.</summary>
    public class HealerBattleTests
    {
        private const float Step = 0.05f;
        private readonly LinearScanUnitSpatialQuery query = new();
        private readonly FrontlineFormationCoordinator frontline = new(50f, "HuntToKill");
        private readonly List<IBattleCombatant> allies = new();
        private readonly List<IDamageable> enemies = new();

        [SetUp]
        public void SetUp()
        {
            radius = 50f;
            pursuit = "HuntToKill";
            allies.Clear();
            enemies.Clear();
        }

        private float radius = 50f;
        private string pursuit = "HuntToKill";

        private UnitTacticsBehaviors Tactics(string roleGroup, string priority, string positioning, string selfPreservation, Vector2 home)
            => UnitTacticsBehaviorsFactory.Build(new UnitTacticsProfile("ProximityOrHit", "TripWide", pursuit, priority, positioning, selfPreservation, home, roleGroup),
                radius, 60f, query, frontline, new RangedSurroundCoordinator(50f, frontline));

        private BattleCharacterUnit Healer(Vector2 at, string priority = "LowestHpRatioAlly", string positioning = "KeepRear", string selfPreservation = "KeepDistance",
            float? hp = null, bool canDie = true, IProjectileLauncher launcher = null)
            => Add(new BattleCharacterUnit(at, true, new BattleUnitStats(60f, 6f, 5f, 3f, 1.5f, 5f, 5f), new PlaceholderDamageFormula(), new PartyMorale(),
                new MoraleWaveCoordinator(0f), query, 2f, Tactics("Supporter", priority, positioning, selfPreservation, at), startingHp: hp, canDie: canDie, projectileLauncher: launcher));

        // 이동하지 않는 아군(이동 속도 0) - 회복 대상 고르기만 보려고.
        private BattleCharacterUnit Ally(Vector2 at, string roleGroup, float hp, float maxHp = 100f)
            => Add(new BattleCharacterUnit(at, true, new BattleUnitStats(maxHp, 10f, 0f, 0f, 1f, 1.5f, 0f), new PlaceholderDamageFormula(), new PartyMorale(),
                new MoraleWaveCoordinator(0f), query, 2f, Tactics(roleGroup, "Nearest", "Charge", "Resilient", at), startingHp: hp));

        private BattleCharacterUnit Enemy(Vector2 at, float moveSpeed = 0f)
        {
            var enemy = new BattleCharacterUnit(at, false, new BattleUnitStats(1000f, 10f, 0f, moveSpeed, 1f, 1.5f, 0f), new PlaceholderDamageFormula(), new PartyMorale(),
                new MoraleWaveCoordinator(0f), query, 2f);
            enemies.Add(enemy);
            return enemy;
        }

        private BattleCharacterUnit Add(BattleCharacterUnit unit)
        {
            allies.Add(unit);
            return unit;
        }

        private void Run(BattleCharacterUnit unit, float seconds)
        {
            for (var t = 0f; t < seconds; t += Step) unit.Tick(Step, enemies, allies);
        }

        private sealed class Launcher : IProjectileLauncher
        {
            public int Count;
            public void Launch(IBattleCombatant shooter, IDamageable target, float attack) => Count++;
        }

        [Test]
        public void Heals_ByAttackValue_PerInterval_WithoutArrow()
        {
            var launcher = new Launcher();
            var ally = Ally(new Vector2(2f, 0f), "Frontline", 50f);
            var healer = Healer(Vector2.zero, launcher: launcher);
            Run(healer, 0.1f);
            Assert.AreEqual(56f, ally.CurrentHp, 0.001f, "첫 회복은 바로, 방어 무관하게 회복량 그대로");
            Run(healer, 1.6f);
            Assert.AreEqual(62f, ally.CurrentHp, 0.001f, "1.5초 뒤 두 번째");
            Assert.AreEqual(0, launcher.Count, "사거리가 길어도 화살을 쏘지 않는다");
        }

        [Test]
        public void Heal_StopsAtMaxHp()
        {
            var ally = Ally(new Vector2(2f, 0f), "Frontline", 97f);
            Run(Healer(Vector2.zero), 5f);
            Assert.AreEqual(100f, ally.CurrentHp, 0.001f);
        }

        [Test]
        public void DoesNotHealSelf_NorAttackEnemy()
        {
            Ally(new Vector2(2f, 0f), "Frontline", 100f);
            var enemy = Enemy(new Vector2(4f, 0f));
            var healer = Healer(Vector2.zero, hp: 10f);
            Run(healer, 5f);
            Assert.AreEqual(10f, healer.CurrentHp, 0.001f);
            Assert.AreEqual(1000f, enemy.CurrentHp, 0.001f);
        }

        [TestCase("LowestHpRatioAlly", 2)]
        [TestCase("NearestAlly", 0)]
        [TestCase("FrontlineAllyFirst", 1)]
        [TestCase("RangedAllyFirst", 3)]
        public void Priority_PicksExpectedAlly(string priority, int expected)
        {
            var units = new[]
            {
                Ally(new Vector2(1f, 0f), "Supporter2", 90f),
                Ally(new Vector2(2f, 0f), "Frontline", 60f),
                Ally(new Vector2(3f, 0f), "Supporter2", 10f),
                Ally(new Vector2(4f, 0f), "RangedDealer", 70f),
            };
            var healer = Healer(Vector2.zero, priority);
            healer.Tick(Step, enemies, allies);
            Assert.AreSame(units[expected], healer.CurrentTarget);
        }

        [TestCase("FrontlineAllyFirst")]
        [TestCase("RangedAllyFirst")]
        public void PreferredRole_FullHp_FallsBackToOthers(string priority)
        {
            Ally(new Vector2(1f, 0f), "Frontline", 100f);
            Ally(new Vector2(2f, 0f), "RangedDealer", 100f);
            var other = Ally(new Vector2(3f, 0f), "Other", 80f);
            var healer = Healer(Vector2.zero, priority);
            healer.Tick(Step, enemies, allies);
            Assert.AreSame(other, healer.CurrentTarget);
        }

        [Test]
        public void Retargets_EachInterval_ToMoreUrgentAlly()
        {
            var first = Ally(new Vector2(1f, 0f), "Frontline", 50f);
            var second = Ally(new Vector2(2f, 0f), "Frontline", 100f);
            var healer = Healer(Vector2.zero);
            Run(healer, 0.1f);
            Assert.AreSame(first, healer.CurrentTarget);
            second.TakeDamage(90f, Enemy(new Vector2(30f, 0f)));
            Run(healer, 1.6f);
            Assert.AreSame(second, healer.CurrentTarget);
        }

        [Test]
        public void KeepRear_StandsBehindAlly_AwayFromEnemy_EvenWithoutHurtAlly()
        {
            var ally = Ally(Vector2.zero, "Frontline", 100f);
            Enemy(new Vector2(2f, 0f));
            var healer = Healer(new Vector2(0f, 4f));
            Run(healer, 5f);
            Assert.Less(healer.Position.x, ally.Position.x - 1f, "적의 반대편");
            Assert.LessOrEqual((healer.Position - ally.Position).magnitude, 5f, "사거리 안");
        }

        [Test]
        public void ApproachHeal_MovesOnlyUntilInRange()
        {
            var ally = Ally(new Vector2(10f, 0f), "Frontline", 50f);
            var healer = Healer(Vector2.zero, positioning: "ApproachHeal");
            Run(healer, 5f);
            Assert.AreEqual(5f, (healer.Position - ally.Position).magnitude, 0.3f);
            Assert.Greater(ally.CurrentHp, 50f);
        }

        [Test]
        public void Stationary_IgnoresAllyOutOfRange_StaysHome()
        {
            var far = Ally(new Vector2(8f, 0f), "Frontline", 10f);
            var near = Ally(new Vector2(3f, 0f), "Frontline", 80f);
            var healer = Healer(Vector2.zero, positioning: "Stationary");
            Run(healer, 2f);
            Assert.AreEqual(10f, far.CurrentHp, 0.001f);
            Assert.Greater(near.CurrentHp, 80f);
            Assert.Less(healer.Position.magnitude, 0.01f);
        }

        [TestCase("KeepDistance", true)]
        [TestCase("HealFirst", false)]
        public void SelfPreservation_ReactsToNearestEnemy_NotHealTarget(string selfPreservation, bool retreats)
        {
            // 회복 대상은 2m 안(1.5m)에 있지만 물러나지 않아야 하고, 적이 붙었을 때만 적의 반대쪽으로 물러난다.
            Ally(new Vector2(1.5f, 0f), "Frontline", 50f);
            var healer = Healer(Vector2.zero, positioning: "ApproachHeal", selfPreservation: selfPreservation);
            Run(healer, 0.5f);
            Assert.Less(healer.Position.magnitude, 0.01f, "적이 없으면 회복 대상이 가까워도 그대로");
            Enemy(new Vector2(-1f, 0f));
            Run(healer, 0.3f);
            Assert.AreEqual(retreats, healer.Position.x > 0.3f);
        }

        [Test]
        public void Retreat_GoesToLargestAllyCluster_NotAwayFromEnemy()
        {
            Ally(new Vector2(-8f, 0f), "RangedDealer", 100f);
            Ally(new Vector2(10f, 0f), "Frontline", 100f);
            Ally(new Vector2(10f, 1f), "Frontline", 100f);
            var healer = Healer(Vector2.zero);
            Enemy(new Vector2(0f, -1f));
            Run(healer, 1f);
            Assert.Greater(healer.Position.x, 1f, "가까운 1명이 아니라 2명이 모인 쪽");
        }

        [Test]
        public void Retreat_GoesAroundEnemyStandingInTheWay()
        {
            Ally(new Vector2(10f, 0f), "Frontline", 100f);
            var healer = Healer(Vector2.zero);
            var enemy = Enemy(new Vector2(1.5f, 0.1f));
            var closest = float.MaxValue;
            for (var i = 0; i < 80; i++)
            {
                Run(healer, Step);
                closest = Mathf.Min(closest, (healer.Position - enemy.Position).magnitude);
            }
            Assert.Greater(closest, 1f, "적을 뚫고 가지 않는다");
            Assert.Greater(healer.Position.x, 5f, "적을 돌아 아군 쪽에 닿는다");
        }

        [Test]
        public void Retreat_BetweenTwoEnemies_DoesNotJitter()
        {
            Ally(new Vector2(8f, 0f), "Frontline", 100f);
            var healer = Healer(Vector2.zero);
            Enemy(new Vector2(0.8f, 0.3f));
            Enemy(new Vector2(0.8f, -0.3f));
            var flips = 0;
            var last = Vector2.zero;
            for (var i = 0; i < 60; i++)
            {
                var before = healer.Position;
                Run(healer, Step);
                var moved = healer.Position - before;
                if (last != Vector2.zero && Vector2.Angle(moved, last) > 90f) flips++;
                last = moved;
            }
            Assert.LessOrEqual(flips, 3, "가장 가까운 적이 번갈아 바뀌어도 방향을 매번 뒤집지 않는다");
        }

        [Test]
        public void KeepDistance_ReleasesLaterThanItStarts_KitingDoesNot()
        {
            bool Retreats(ISelfPreservationModifier modifier, float distance)
                => modifier.TryGetOverrideMovement(Step, Vector2.zero, Enemy(new Vector2(distance, 0f)), 5f, out _);

            var healer = SelfPreservationModifierFactory.Create("KeepDistance");
            Assert.IsFalse(Retreats(healer, 2.1f));
            Assert.IsTrue(Retreats(healer, 1.9f));
            Assert.IsTrue(Retreats(healer, 2.1f), "시작한 뒤에는 경계를 조금 넘어도 계속");
            Assert.IsFalse(Retreats(healer, 2.6f));

            var archer = SelfPreservationModifierFactory.Create("Kiting");
            Assert.IsTrue(Retreats(archer, 1.9f));
            Assert.IsFalse(Retreats(archer, 2.1f), "궁수는 기존과 같다");
        }

        [Test]
        public void FallBackOnHit_RetreatsAfterHit()
        {
            Ally(new Vector2(3f, 0f), "Frontline", 50f);
            var enemy = Enemy(new Vector2(-1f, 0f));
            var healer = Healer(Vector2.zero, positioning: "ApproachHeal", selfPreservation: "FallBackOnHit");
            Run(healer, 0.3f);
            Assert.Less(healer.Position.magnitude, 0.01f);
            healer.TakeDamage(5f, enemy);
            Run(healer, 0.4f);
            Assert.Greater(healer.Position.x, 0.5f);
        }

        [TestCase("ApproachHeal")]
        [TestCase("KeepRear")]
        public void HoldPosition_SkipsUnreachableAlly_HealsNearOne(string positioning)
        {
            radius = 10f;
            pursuit = "HoldPosition";
            var far = Ally(new Vector2(18f, 0f), "Frontline", 10f);
            var near = Ally(new Vector2(0f, 3f), "Frontline", 50f);
            Run(Healer(Vector2.zero, positioning: positioning), 10f);
            Assert.AreEqual(10f, far.CurrentHp, 0.001f);
            Assert.Greater(near.CurrentHp, 80f);
        }

        [Test]
        public void HoldPosition_KeepRearSpotOutsideZone_StillHealsAllyNearEdge()
        {
            // 적이 안쪽 옆에 있어 등질 자리가 반경 밖 - 경계로 당겨져도 회복이 끊기지 않아야 한다.
            radius = 10f;
            pursuit = "HoldPosition";
            var ally = Ally(new Vector2(14.5f, 0f), "Frontline", 100f, 1000f);
            Enemy(new Vector2(9f, -4f));
            Run(Healer(Vector2.zero, selfPreservation: "HealFirst"), 20f);
            Assert.Greater(ally.CurrentHp, 140f);
        }

        [Test]
        public void NoPursuit_AfterLeavingRadius_SwitchesToAllyInside()
        {
            radius = 10f;
            pursuit = "NoPursuit";
            var far = Ally(new Vector2(18f, 0f), "Frontline", 10f, 1000f);
            var near = Ally(new Vector2(0f, 3f), "Frontline", 500f, 1000f);
            Run(Healer(Vector2.zero, positioning: "ApproachHeal"), 30f);
            Assert.Greater(far.CurrentHp, 10f, "처음엔 위급한 먼 아군에게 간다");
            Assert.Greater(near.CurrentHp, 560f, "이탈 판정 뒤에는 반경 안의 아군을 계속 회복한다");
        }

        [Test]
        public void Cooldown_ElapsesWhileIdle_FirstHealIsImmediate()
        {
            var ally = Ally(new Vector2(2f, 0f), "Frontline", 95f);
            var healer = Healer(Vector2.zero);
            Run(healer, 5f);
            Assert.AreEqual(100f, ally.CurrentHp, 0.001f);
            ally.TakeDamage(50f, Enemy(new Vector2(40f, 0f)));
            var damaged = ally.CurrentHp;
            Run(healer, 0.1f);
            Assert.AreEqual(damaged + 6f, ally.CurrentHp, 0.001f);
        }

        [Test]
        public void UnrecognizedEnemy_IsIgnored_UntilInsideRadius()
        {
            radius = 10f;
            Ally(new Vector2(0f, 1.5f), "Frontline", 100f);
            Enemy(new Vector2(30f, 0f));
            var healer = Healer(Vector2.zero);
            Run(healer, 3f);
            Assert.Less(healer.Position.magnitude, 0.01f);
            Enemy(new Vector2(8f, 0f));
            Run(healer, 3f);
            Assert.Less(healer.Position.x, -1f);
        }

        [Test]
        public void OnlyHealersLeft_AllFlee()
        {
            var a = Healer(Vector2.zero);
            var b = Healer(new Vector2(2f, 0f), hp: 30f);
            Enemy(new Vector2(10f, 0f));
            a.Tick(Step, enemies, allies);
            b.Tick(Step, enemies, allies);
            Assert.IsTrue(a.IsFleeing);
            Assert.IsTrue(b.IsFleeing);
        }

        [Test]
        public void LastFighterFlees_HealerFlees()
        {
            var fighter = Ally(new Vector2(2f, 0f), "Frontline", 50f);
            var healer = Healer(Vector2.zero);
            healer.Tick(Step, enemies, allies);
            Assert.IsFalse(healer.IsFleeing);
            fighter.DecideFlee();
            healer.Tick(Step, enemies, allies);
            Assert.IsTrue(healer.IsFleeing);
        }

        [Test]
        public void CannotDie_StopsAtOne_FleesStillTargetable_HpKeptUntilLeaving()
        {
            Ally(new Vector2(3f, 0f), "Frontline", 100f);
            var enemy = Enemy(new Vector2(-1f, 0f));
            var healer = Healer(Vector2.zero, canDie: false);
            var fled = 0;
            var died = 0;
            healer.OnFled += () => fled++;
            healer.OnDied += () => died++;

            healer.TakeDamage(999f, enemy);
            Assert.AreEqual(1f, healer.CurrentHp);
            Assert.IsTrue(healer.IsFleeing);
            Assert.IsTrue(healer.IsAlive, "도주 중에도 표적으로 남는다");
            healer.TakeDamage(999f, enemy);
            healer.ReceiveHeal(6f);
            Assert.AreEqual(1f, healer.CurrentHp);

            Run(healer, 3f);
            Assert.AreEqual(1, fled);
            Assert.AreEqual(0, died);
            Assert.AreEqual(1f, healer.CurrentHp);
        }

        [Test]
        public void CannotDie_StartingAtOne_FightsUntilFirstHit()
        {
            Ally(new Vector2(3f, 0f), "Frontline", 50f);
            var healer = Healer(Vector2.zero, hp: 1f, canDie: false);
            Run(healer, 1f);
            Assert.IsFalse(healer.IsFleeing);
            healer.TakeDamage(1f, Enemy(new Vector2(20f, 0f)));
            Assert.IsTrue(healer.IsFleeing);
        }

        [Test]
        public void CanDie_Default_Dies()
        {
            Ally(new Vector2(3f, 0f), "Frontline", 50f);
            var healer = Healer(Vector2.zero);
            healer.TakeDamage(999f, Enemy(new Vector2(20f, 0f)));
            Assert.AreEqual(0f, healer.CurrentHp);
            Assert.IsFalse(healer.IsAlive);
        }
    }
}
