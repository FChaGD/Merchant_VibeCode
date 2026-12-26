using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>공격 대상 갱신(기획 08 §5.1-2, 설계 163 §8). 전투 규칙을 거치지 않고 실제 유닛과 군집 계산으로 본다.</summary>
    public class TargetRefreshTests
    {
        private const float Step = BattleTickClock.TickSeconds;
        private readonly LinearScanUnitSpatialQuery query = new();
        private readonly FrontlineFormationCoordinator frontline = new(50f, "HuntToKill");
        private UnitCrowd crowd;
        private PartyMorale morale;

        [SetUp]
        public void SetUp()
        {
            crowd = new UnitCrowd();
            morale = new PartyMorale();
        }

        private BattleCharacterUnit Unit(float x, float y, bool isAlly, float speed = 0f, UnitTacticsBehaviors tactics = null, float range = 1.5f, float attack = 1f, float hp = 1000f, float? startingHp = null, bool canDie = true)
        {
            var unit = new BattleCharacterUnit(new Vector2(x, y), isAlly, new BattleUnitStats(hp, attack, 0f, speed, 1f, range, 0f), new PlaceholderDamageFormula(), morale,
                new MoraleWaveCoordinator(0f), query, 50f, tactics, startingHp: startingHp, canDie: canDie, crowd: crowd);
            crowd.Register(unit);
            return unit;
        }

        private UnitTacticsBehaviors Tactics(string priority, string pursuit = "Autonomous") => UnitTacticsBehaviorsFactory.Build(
            new UnitTacticsProfile("OneSecondDelay", "FieldWide", pursuit, priority, "Charge", "Resilient", Vector2.zero, "Frontline"), 50f, 60f, query, frontline, new RangedSurroundCoordinator(50f, frontline));

        private static void Recognize(UnitTacticsBehaviors tactics, params IDamageable[] enemies) => tactics.RecognitionTracker.TickAndGetRecognized(2f, enemies, tactics.RadiusZone);

        private static void Aim(BattleCharacterUnit unit, IDamageable target) =>
            typeof(BattleCharacterUnit).GetField("target", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(unit, target);

        private void Run(float seconds, BattleCharacterUnit unit, params IDamageable[] enemies)
        {
            for (var t = 0f; t < seconds; t += Step)
            {
                crowd.BeginTick(Step);
                unit.Tick(Step, enemies, new IBattleCombatant[] { unit });
                crowd.UpdatePosition(unit);
            }
        }

        [Test]
        public void WithoutTactics_SwitchesToOpponentInRange_ButKeepsTargetWhileFighting()
        {
            var unit = Unit(0f, 0f, false);
            var far = Unit(10f, 0f, true);
            var beside = Unit(0f, 1.2f, true);
            Aim(unit, far);
            Run(0.3f, unit, far, beside);
            Assert.AreSame(beside, unit.CurrentTarget);

            var closer = Unit(0f, -1f, true);
            Run(0.6f, unit, far, beside, closer);
            Assert.AreSame(beside, unit.CurrentTarget, "사거리 안의 대상은 더 가까운 적이 와도 유지한다");
        }

        [Test]
        public void DuringAttackMotion_KeepsTarget()
        {
            var unit = Unit(0f, 0f, false);
            var far = Unit(10f, 0f, true);
            var beside = Unit(0f, 1.2f, true);
            Aim(unit, far);
            typeof(BattleCharacterUnit).GetField("attackRemaining", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(unit, 0.6f);
            Run(0.5f, unit, far, beside);
            Assert.AreSame(far, unit.CurrentTarget);
            Run(0.5f, unit, far, beside);
            Assert.AreSame(beside, unit.CurrentTarget, "동작이 끝나면 바꾼다");
        }

        [Test]
        public void EqualBlockerInRange_IsAttacked_WithoutWaitingForCheck()
        {
            // 순번이 뒤인 유닛은 첫 확인이 0.25초 뒤라, 그 전에 바뀌면 길을 막은 적을 바로 본 것이다.
            for (var i = 0; i < TargetRefreshTuning.CheckPhases - 1; i++) Unit(40f, i * 2f, false);
            var unit = Unit(0f, 0f, false, speed: 3f);
            var far = Unit(10f, 0f, true);
            var blocker = Unit(1.3f, 0f, true);
            Aim(unit, far);
            Run(0.1f, unit, far, blocker);
            Assert.AreSame(blocker, unit.CurrentTarget);
        }

        [Test]
        public void ProtectedObject_IsNotSwitchedTo()
        {
            var unit = Unit(0f, 0f, false);
            var far = Unit(10f, 0f, true);
            var wagon = new BattleProtectedUnit(new Vector2(0f, 1f), 100f, null, 0.5f, ProtectedUnitKind.Wagon);
            Aim(unit, far);
            Run(0.5f, unit, far, wagon);
            Assert.AreSame(far, unit.CurrentTarget, "지나치는 마차로 바꾸지 않는다");
        }

        [TestCase("Nearest", 1f, 1000f, 1f, 500f, true)]
        [TestCase("HighestAttack", 5f, 1000f, 5f, 1000f, true)]
        [TestCase("HighestAttack", 4f, 1000f, 5f, 1000f, false)]
        [TestCase("LowestHp", 1f, 500f, 1f, 500f, true)]
        [TestCase("LowestHp", 1f, 600f, 1f, 500f, false)]
        [TestCase("HighestHpRatio", 1f, 1000f, 1f, 1000f, true)]
        [TestCase("HighestHpRatio", 1f, 900f, 1f, 1000f, false)]
        public void WithTactics_SwitchesOnlyToEqualOrBetterRank(string priority, float besideAttack, float besideHp, float farAttack, float farHp, bool switches)
        {
            var tactics = Tactics(priority);
            var unit = Unit(0f, 0f, true, tactics: tactics);
            var far = Unit(10f, 0f, false, attack: farAttack, startingHp: farHp);
            var beside = Unit(0f, 1.2f, false, attack: besideAttack, startingHp: besideHp);
            Recognize(tactics, far, beside);
            Aim(unit, far);
            Run(0.3f, unit, far, beside);
            Assert.AreSame(switches ? beside : far, unit.CurrentTarget);
        }

        [TestCase(2.9f, true)]
        [TestCase(3.1f, false)]
        public void DeepestPenetration_TreatsOneMeterDifferenceAsEqual(float besideDistance, bool equal)
        {
            var selector = TargetSelectorFactory.Create("DeepestPenetration", query);
            Assert.AreEqual(equal, selector.IsAtLeastAsGood(Unit(besideDistance, 0f, false), Unit(0f, 2f, false)));
            Assert.IsTrue(selector.IsAtLeastAsGood(Unit(1f, 0f, false), Unit(0f, 2f, false)), "더 깊이 들어온 적");
        }

        [TestCase("HighestAttack")]
        [TestCase("LowestHp")]
        [TestCase("HighestHpRatio")]
        public void Select_PrefersNearest_WhenRankIsEqual(string priority)
        {
            var first = Unit(8f, 0f, false);
            var near = Unit(2f, 0f, false);
            Assert.AreSame(near, TargetSelectorFactory.Create(priority, query).Select(Vector2.zero, new IDamageable[] { first, near }));
        }

        [Test]
        public void IgnoresUnrecognized_AndFleeing()
        {
            var tactics = Tactics("Nearest");
            var unit = Unit(0f, 0f, true, tactics: tactics);
            var far = Unit(10f, 0f, false);
            var hidden = Unit(0f, 1.2f, false);
            Recognize(tactics, far);
            Aim(unit, far);
            Run(0.5f, unit, far, hidden);
            Assert.AreSame(far, unit.CurrentTarget, "아직 인식하지 못한 적");

            var runner = Unit(0f, -1.2f, false, canDie: false);
            runner.TakeDamage(5000f, unit);
            Assert.IsTrue(runner.IsFleeing);
            Recognize(tactics, far, runner);
            Run(0.5f, unit, far, runner);
            Assert.AreSame(far, unit.CurrentTarget, "도주 중인 적");
        }

        [Test]
        public void HuntToKill_KeepsTarget_UntilBlockedForOneSecond()
        {
            var tactics = Tactics("Nearest", "HuntToKill");
            var unit = Unit(0f, 0f, true, speed: 3f, tactics: tactics);
            var far = Unit(12f, 0f, false);
            // 양옆이 막힌 자리 - 어느 쪽으로 돌아도 나아갈 수 없다.
            var pocket = Enumerable.Range(-6, 13).Select(i => Unit(3f - Mathf.Abs(i) * 0.6f, i * 0.8f, false)).ToArray();
            var enemies = pocket.Append(far).Cast<IDamageable>().ToArray();
            Recognize(tactics, enemies);
            Aim(unit, far);
            Run(1f, unit, enemies);
            Assert.AreSame(far, unit.CurrentTarget, "사거리 안에 다른 적이 있어도 쫓던 적을 유지한다");
            Run(4f, unit, enemies);
            CollectionAssert.Contains(pocket, unit.CurrentTarget);
        }

        [Test]
        public void Blocked_CountsSidewaysMovement_AndResetsOnProgressOrClearPath()
        {
            var target = Unit(5f, 0f, false);
            var state = TargetRefreshState.Create(0);
            bool Blocked(float seconds, float distance, bool isBlocked = true)
            {
                var result = false;
                for (var t = 0f; t < seconds; t += Step) result = state.AdvanceBlocked(Step, target, distance, isBlocked);
                return result;
            }
            Assert.IsFalse(Blocked(0.9f, 5f));
            Assert.IsTrue(Blocked(0.2f, 5.3f), "움직여도 거리가 줄지 않으면 막힌 것이다");
            Assert.IsFalse(Blocked(0.9f, 4.9f), "나아가면 다시 센다");
            Assert.IsFalse(Blocked(0.1f, 4.9f, false));
            Assert.IsTrue(Blocked(0.2f, 4.9f), "잠깐 트인 것으로는 비우지 않는다");
            Blocked(0.4f, 4.9f, false);
            Assert.IsFalse(Blocked(0.9f, 4.9f), "길이 트이면 비운다");
        }

        [Test]
        public void Checks_AreSpreadAcrossUnits_AndEveryUnitChecksFourTimesPerSecond()
        {
            var states = Enumerable.Range(0, 30).Select(TargetRefreshState.Create).ToArray();
            var counts = new int[states.Length];
            for (var tick = 0; tick < 60; tick++)
            {
                var due = 0;
                for (var i = 0; i < states.Length; i++)
                {
                    if (!states[i].AdvanceCheck(Step)) continue;
                    counts[i]++;
                    due++;
                }
                Assert.LessOrEqual(due, 6, "한 틱에 몰리지 않는다");
            }
            Assert.That(counts, Is.All.InRange(3, 5));
        }

        [Test]
        public void Refresh_DoesNotRollFlee()
        {
            var unit = Unit(0f, 0f, false);
            // 사기 0이면 판정하는 순간 반드시 도주한다.
            typeof(BattleCharacterUnit).GetField("unitMorale", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(unit, 0f);
            typeof(BattleCharacterUnit).GetField("personalTargetMorale", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(unit, 0f);
            var far = Unit(10f, 0f, true);
            var beside = Unit(0f, 1.2f, true);
            Aim(unit, far);
            Run(0.3f, unit, far, beside);
            Assert.AreSame(beside, unit.CurrentTarget);
            Assert.IsFalse(unit.IsFleeing);
        }

        // 양쪽 모두 서로를 노리지 않고 마주 지나간다. 앞서 고른 쪽이 어느 쪽이든 결과가 같아야 한다.
        [TestCase(0, 0)]
        [TestCase(1, -1)]
        [TestCase(1, 1)]
        public void ApproachingOpponents_BothPassOnTheirRight(int leftSide, int rightSide)
        {
            var a = Unit(0f, 0f, true, speed: 3f);
            var b = Unit(2.4f, 0f, false, speed: 3f);
            var goalA = Unit(30f, 0f, false);
            var goalB = Unit(-30f, 0f, true);
            crowd.BeginTick(Step);
            a.Tick(Step, new[] { goalA }, new IBattleCombatant[0]);
            b.Tick(Step, new[] { goalB }, new IBattleCombatant[0]);
            crowd.BeginTick(Step);
            var stateA = new UnitCrowdAvoidanceState { Side = leftSide };
            var stateB = new UnitCrowdAvoidanceState { Side = rightSide };
            var wayA = crowd.FindWaypoint(a, a.Position, goalA.Position, goalA, Step, ref stateA) - a.Position;
            var wayB = crowd.FindWaypoint(b, b.Position, goalB.Position, goalB, Step, ref stateB) - b.Position;
            Assert.Less(wayA.y, -0.1f, "동쪽으로 가는 유닛의 오른쪽은 남쪽");
            Assert.Greater(wayB.y, 0.1f, "서쪽으로 가는 유닛의 오른쪽은 북쪽");
            Assert.AreSame(b, stateA.Blocker);
        }

        [Test]
        public void Blocker_IsReported_OnlyForOpponentsOnTheWayToTarget()
        {
            var self = Unit(0f, 0f, true);
            var target = Unit(6f, 0f, false);
            var ally = Unit(1.5f, 0f, true);
            var state = default(UnitCrowdAvoidanceState);
            crowd.FindWaypoint(self, self.Position, target.Position, target, Step, ref state);
            Assert.IsNull(state.Blocker, "같은 편");

            var opponent = Unit(1.2f, 0f, false);
            crowd.FindWaypoint(self, self.Position, target.Position, target, Step, ref state);
            Assert.AreSame(opponent, state.Blocker);
            crowd.FindWaypoint(self, self.Position, new Vector2(4f, 0f), target, Step, ref state);
            Assert.IsNull(state.Blocker, "대열 자리로 가는 길");
            crowd.FindWaypoint(self, new Vector2(0f, -20f), target.Position, target, Step, ref state);
            Assert.IsNull(state.Blocker, "막히지 않은 길");
            Assert.IsNotNull(ally);
        }
    }
}
