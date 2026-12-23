using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 도주 판정 시점(기획 08 §7.6) - 하락 파동·대상 (재)결정·피격 때만 판정하고 매 틱 판정하지 않는다. 사기 0이면 판정 확률이 100%라
    /// "도주했다 = 판정이 일어났다"로 본다.
    /// </summary>
    public class BattleFleeCheckTests
    {
        private const float Step = 0.05f;
        private readonly LinearScanUnitSpatialQuery query = new();
        private readonly List<IDamageable> enemies = new();
        private readonly List<IBattleCombatant> sameSide = new();

        [SetUp]
        public void SetUp()
        {
            enemies.Clear();
            sameSide.Clear();
        }

        private BattleCharacterUnit Unit(Vector2 at, bool withTactics, float hp = 1000f)
        {
            var frontline = new FrontlineFormationCoordinator(10f, "OffensiveJudgment");
            var tactics = withTactics
                ? UnitTacticsBehaviorsFactory.Build(new UnitTacticsProfile("ProximityOrHit", "TripWide", "OffensiveJudgment", "Nearest", "Charge", "Resilient", at, "Frontline"),
                    10f, 60f, query, frontline, new RangedSurroundCoordinator(10f, frontline))
                : null;
            // 사기 동기화 0 - 시험 중 사기가 움직이지 않게.
            return new BattleCharacterUnit(at, withTactics, new BattleUnitStats(hp, 10f, 0f, 0f, 1f, 1.5f, 0f), new PlaceholderDamageFormula(), new PartyMorale(),
                new MoraleWaveCoordinator(0f), query, 100f, tactics);
        }

        private static void BreakMorale(BattleCharacterUnit unit)
            => typeof(BattleCharacterUnit).GetField("unitMorale", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(unit, 0f);

        private void Run(BattleCharacterUnit unit, int ticks)
        {
            for (var i = 0; i < ticks; i++) unit.Tick(Step, enemies, sameSide);
        }

        [Test]
        public void Ally_WithoutRecognizedEnemy_NeverRolls_ThenRollsWhenFound()
        {
            var unit = Unit(Vector2.zero, withTactics: true);
            BreakMorale(unit);
            enemies.Add(Unit(new Vector2(40f, 0f), withTactics: false));
            Run(unit, 200);
            Assert.IsFalse(unit.IsFleeing, "인식한 적이 없는 동안 판정하지 않는다");
            enemies.Add(Unit(new Vector2(5f, 0f), withTactics: false));
            Run(unit, 1);
            Assert.IsTrue(unit.IsFleeing, "대상을 정한 순간 판정한다");
        }

        [Test]
        public void Enemy_WithoutTarget_NeverRolls_ThenRollsWhenFound()
        {
            var unit = Unit(Vector2.zero, withTactics: false);
            BreakMorale(unit);
            Run(unit, 200);
            Assert.IsFalse(unit.IsFleeing);
            enemies.Add(Unit(new Vector2(5f, 0f), withTactics: true));
            Run(unit, 1);
            Assert.IsTrue(unit.IsFleeing);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AttackingSameTarget_DoesNotRoll(bool withTactics)
        {
            var target = Unit(new Vector2(1.2f, 0f), !withTactics, hp: 100000f);
            enemies.Add(target);
            var unit = Unit(Vector2.zero, withTactics);
            Run(unit, 1);
            BreakMorale(unit);
            Run(unit, 200);
            Assert.Less(target.CurrentHp, target.MaxHp, "공격은 하고 있었다");
            Assert.IsFalse(unit.IsFleeing, "공격은 판정 조건이 아니다");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Hit_Rolls(bool withTactics)
        {
            var attacker = Unit(new Vector2(1.2f, 0f), !withTactics);
            var unit = Unit(Vector2.zero, withTactics);
            BreakMorale(unit);
            unit.TakeDamage(1f, attacker);
            Assert.IsTrue(unit.IsFleeing);
        }

        [Test]
        public void MoraleWave_RollsOnlyWhenFalling()
        {
            var unit = Unit(Vector2.zero, withTactics: true);
            BreakMorale(unit);
            unit.ReceiveMoraleWave(4f);
            Assert.IsFalse(unit.IsFleeing);
            unit.ReceiveMoraleWave(-10f);
            Assert.IsTrue(unit.IsFleeing);
        }
    }
}
