using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Core.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>전투 유닛끼리의 밀어내기·옆 돌기(설계 161 §7). 계산은 UnitCrowd로, 연결은 실제 유닛과 전투 루프로 본다.</summary>
    public class UnitCrowdTests
    {
        private const float Step = 1f / 60f;
        private readonly LinearScanUnitSpatialQuery query = new();
        private readonly FrontlineFormationCoordinator frontline = new(50f, "HuntToKill");
        private UnitCrowd crowd;

        [SetUp]
        public void SetUp() => crowd = new UnitCrowd();

        private BattleCharacterUnit Unit(float x, float y, bool isAlly, float speed = 0f, UnitTacticsBehaviors tactics = null, bool canDie = true, float range = 1.5f) =>
            new(new Vector2(x, y), isAlly, new BattleUnitStats(1000f, 1f, 0f, speed, 1f, range, 0f), new PlaceholderDamageFormula(), new PartyMorale(),
                new MoraleWaveCoordinator(0f), query, 50f, tactics, canDie: canDie, crowd: crowd);

        private BattleCharacterUnit Registered(float x, float y, bool isAlly, bool canDie = true)
        {
            var unit = Unit(x, y, isAlly, canDie: canDie);
            crowd.Register(unit);
            return unit;
        }

        private BattleSimulationLoop Loop(IEnumerable<BattleCharacterUnit> allies, IEnumerable<BattleCharacterUnit> enemies) =>
            new(allies.Cast<IBattleCombatant>().ToList(), enemies.Cast<IBattleCombatant>().ToList(), new List<BattleProtectedUnit>(), 60f, 70f, frontline,
                new RangedSurroundCoordinator(50f, frontline), new MoraleWaveCoordinator(0f), new MoraleWaveCoordinator(0f), crowd: crowd);

        private Vector2 Waypoint(IBattleCombatant self, Vector2 destination, IDamageable target = null)
        {
            var state = default(UnitCrowdAvoidanceState);
            return crowd.FindWaypoint(self, self.Position, destination, target, Step, ref state);
        }

        [Test]
        public void Push_SameForBothSides_ProportionalToDepth_ZeroOutsideRadius()
        {
            var self = Registered(0f, 0f, true);
            var other = Registered(0.8f, 0f, false);
            Assert.AreEqual(-2f, crowd.ComputePushVelocity(self, self.Position).x, 0.001f, "0.2m 겹침 x 10");
            Assert.AreEqual(2f, crowd.ComputePushVelocity(other, other.Position).x, 0.001f);
            Assert.AreEqual(Vector2.zero, crowd.ComputePushVelocity(self, new Vector2(-0.2f, 0f)), "1m 떨어지면 밀지 않는다");
        }

        [Test]
        public void Push_IsCapped_AndSeparatesIdenticalPositions()
        {
            var self = Registered(0f, 0f, false);
            for (var i = 0; i < 10; i++) Registered(0.1f, 0f, false);
            Assert.AreEqual(6f, crowd.ComputePushVelocity(self, self.Position).magnitude, 0.001f);

            crowd = new UnitCrowd();
            var same = Registered(0f, 0f, true);
            Registered(0f, 0f, false);
            Assert.AreEqual(6f, crowd.ComputePushVelocity(same, same.Position).magnitude, 0.001f, "같은 좌표여도 떨어진다");
        }

        [Test]
        public void FleeingOpponent_DoesNotPush_ButIsPushed()
        {
            var fighter = Registered(0f, 0f, true);
            var runner = Registered(0.5f, 0f, false, canDie: false);
            runner.TakeDamage(5000f, fighter); // 사망 불가 유닛은 HP 1에서 강제 도주한다.
            Assert.IsTrue(runner.IsFleeing);
            Assert.AreEqual(Vector2.zero, crowd.ComputePushVelocity(fighter, fighter.Position));
            Assert.Greater(crowd.ComputePushVelocity(runner, runner.Position).x, 0f);
        }

        [Test]
        public void Waypoint_GoesAroundBlocker_NotTarget_NotThingsBehindOrBeyond()
        {
            var self = Registered(0f, 0f, true);
            var destination = new Vector2(5f, 0f);
            Assert.AreEqual(destination, Waypoint(self, destination), "막는 유닛이 없으면 그대로");

            var blocker = Registered(1.5f, 0.2f, false);
            Assert.Less(Waypoint(self, destination).y, -0.1f, "막는 유닛이 왼쪽으로 치우쳤으면 오른쪽으로 돈다");
            Assert.AreEqual(destination, Waypoint(self, destination, blocker), "공격 대상은 피하지 않는다");
            Assert.AreEqual(new Vector2(1f, 0f), Waypoint(self, new Vector2(1f, 0f)), "목적지보다 먼 유닛은 막지 않는다");
            Assert.AreEqual(new Vector2(-5f, 0f), Waypoint(self, new Vector2(-5f, 0f)), "뒤쪽 유닛은 막지 않는다");
        }

        [Test]
        public void Waypoint_IgnoresMovingAlly_AvoidsStandingAlly()
        {
            var self = Registered(0f, 0f, true);
            var walker = Unit(1.5f, 0f, true, speed: 3f);
            crowd.Register(walker);
            var destination = new Vector2(5f, 0f);
            crowd.BeginTick(Step);
            Assert.AreNotEqual(destination, Waypoint(self, destination), "서 있는 같은 편은 비켜 간다");

            walker.Tick(Step, new List<IDamageable> { Unit(20f, 0f, false) }, new List<IBattleCombatant>());
            crowd.BeginTick(Step);
            Assert.AreEqual(destination, Waypoint(self, destination), "함께 움직이는 같은 편은 피하지 않는다");
        }

        [Test]
        public void Waypoint_PrefersLessCrowdedSide_AndKeepsSideAcrossBlockers()
        {
            var self = Registered(0f, 0f, true);
            Registered(1.5f, -0.1f, false); // 혼자면 왼쪽(+y)으로 돌 위치
            Registered(1.2f, 1.3f, false);
            Registered(1.8f, 1.5f, false);
            var state = default(UnitCrowdAvoidanceState);
            var destination = new Vector2(6f, 0f);
            Assert.Less(crowd.FindWaypoint(self, self.Position, destination, null, Step, ref state).y, 0f, "왼쪽이 붐비면 오른쪽으로");
            Assert.AreEqual(-1, state.Side);

            var clear = new Vector2(0f, -30f);
            crowd.FindWaypoint(self, clear, clear + Vector2.right, null, 0.2f, ref state);
            Assert.AreEqual(-1, state.Side, "잠깐 트여도 도는 쪽을 기억한다");
            crowd.FindWaypoint(self, clear, clear + Vector2.right, null, 0.1f, ref state);
            Assert.AreEqual(0, state.Side);
        }

        // 대열·방진 자리는 1m 간격이다. 이웃이 서 있어도 빈자리에는 들어가고, 차 있으면 앞에서 멈춘다(계속 돌지 않는다).
        [TestCase(5f, 0f, false, "0,1 0,-1")]
        [TestCase(5f, 3f, false, "0,1 0,-1")]
        [TestCase(-5f, 0.5f, false, "0,1 0,-1 1,0")]
        [TestCase(5f, 0.5f, false, "-1,0 0,1 0,-1 1,1 1,-1 -1,1 -1,-1")]
        [TestCase(5f, 0f, true, "0,0")]
        [TestCase(5f, 2f, true, "0,0 0,1 0,-1")]
        public void Spot_IsEntered_BetweenNeighbors_OrStopsWhenTaken(float x, float y, bool taken, string neighbors)
        {
            var self = Registered(99f, 99f, true);
            foreach (var neighbor in neighbors.Split(' ').Select(n => n.Split(','))) Registered(float.Parse(neighbor[0]), float.Parse(neighbor[1]), true);
            var position = new Vector2(x, y);
            var state = default(UnitCrowdAvoidanceState);
            var lastSecond = 0f;
            for (var i = 0; i < 360; i++)
            {
                var before = position;
                var waypoint = crowd.FindWaypoint(self, position, Vector2.zero, null, Step, ref state);
                position = Vector2.MoveTowards(position, waypoint, 3f * Step);
                position += crowd.ComputePushVelocity(self, position) * Step;
                if (i >= 300) lastSecond += (position - before).magnitude;
            }
            if (taken) Assert.That(position.magnitude, Is.InRange(0.9f, 1.5f), "자리 앞에서 멈춘다");
            else Assert.Less(position.magnitude, 0.1f, "빈자리에 들어간다");
            Assert.Less(lastSecond, 0.1f, "도착한 뒤 돌거나 떨지 않는다");
        }

        [Test]
        public void BlockedAttacker_ReachesTarget_AroundLineOfOpponents()
        {
            // 아군 하나가 줄에 막힌 대상에게 간다. 줄은 1m 간격이라 사이로 지나갈 수 없다. 맞으면 때린 쪽으로 대상을 바꾸므로 줄은 공격하지 않게 사거리 0으로 둔다.
            // 추살이라 옆을 지나는 줄로 대상을 바꾸지 않는다. 정상적으로 돌아가는 중에 "1초 막힘"(설계 163)으로 오판하지 않는지도 함께 본다.
            var tactics = UnitTacticsBehaviorsFactory.Build(new UnitTacticsProfile("OneSecondDelay", "FieldWide", "HuntToKill", "Nearest", "Charge", "Resilient", Vector2.zero, "Frontline"),
                50f, 60f, query, frontline, new RangedSurroundCoordinator(50f, frontline));
            var wall = Enumerable.Range(-2, 5).Select(i => Unit(5f, i, false, range: 0f)).ToList();
            var target = Unit(8f, 0f, false);
            var attacker = Unit(0f, 0.1f, true, speed: 3f, tactics: tactics);
            typeof(BattleCharacterUnit).GetField("target", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(attacker, target);
            var loop = Loop(new[] { attacker }, wall.Append(target));
            var closest = float.MaxValue;
            for (var t = 0f; t < 10f && Vector2.Distance(attacker.Position, target.Position) > 1.5f; t += Step)
            {
                loop.Tick(Step);
                closest = Mathf.Min(closest, wall.Min(w => Vector2.Distance(w.Position, attacker.Position)));
            }
            Assert.LessOrEqual(Vector2.Distance(attacker.Position, target.Position), 1.5f, "돌아서 닿는다");
            Assert.AreSame(target, attacker.CurrentTarget);
            Assert.Greater(closest, 0.5f, "줄을 뚫고 지나가지 않는다");
        }

        [TestCase(1f / 60f)]
        [TestCase(1f / 20f)]
        [TestCase(0.1f)]
        public void Loop_SeparatesBothSides_AndUnitsAddedMidBattle_AtAnyFrameRate(float step)
        {
            var allies = Enumerable.Range(0, 5).Select(_ => Unit(0f, 0f, true)).ToList();
            var enemies = Enumerable.Range(0, 5).Select(_ => Unit(0f, 0f, false)).ToList();
            var loop = Loop(allies, enemies);
            for (var t = 0f; t < 3f; t += step) loop.Tick(step);
            var late = Unit(allies[0].Position.x + 0.05f, allies[0].Position.y, true);
            loop.RegisterAdditionalUnit(late, isAlly: true);
            for (var t = 0f; t < 3f; t += step) loop.Tick(step);

            var units = allies.Concat(enemies).Append(late).ToList();
            foreach (var a in units)
                foreach (var b in units.Where(b => b != a)) Assert.Greater(Vector2.Distance(a.Position, b.Position), 0.9f);
            var before = units.Select(u => u.Position).ToList();
            loop.Tick(step);
            for (var i = 0; i < units.Count; i++) Assert.Less(Vector2.Distance(before[i], units[i].Position), 0.02f, "자리를 잡으면 떨지 않는다");
        }

        [TestCase("0,0")]
        [TestCase("1,0 -1,0 0,1 0,-1 1,1 1,-1 -1,1 -1,-1")]
        public void Returning_Finishes_EvenIfHomeIsOccupiedOrEnclosed(string neighbors)
        {
            var tactics = UnitTacticsBehaviorsFactory.Build(new UnitTacticsProfile("ProximityOrHit", "TripWide", "HuntToKill", "Nearest", "Charge", "Resilient", Vector2.zero, "Frontline"),
                50f, 60f, query, frontline, new RangedSurroundCoordinator(50f, frontline));
            var returning = typeof(BattleCharacterUnit).GetField("isReturning", BindingFlags.NonPublic | BindingFlags.Instance);
            var unit = Unit(5f, 0f, true, speed: 3f, tactics: tactics);
            crowd.Register(unit);
            foreach (var neighbor in neighbors.Split(' ').Select(n => n.Split(','))) Registered(float.Parse(neighbor[0]), float.Parse(neighbor[1]), true); // 틱을 돌리지 않아 자리를 비켜 주지 않는다.
            returning.SetValue(unit, true);
            for (var t = 0f; t < 6f && (bool)returning.GetValue(unit); t += Step)
            {
                crowd.BeginTick(Step);
                unit.Tick(Step, new List<IDamageable>(), new List<IBattleCombatant>());
            }
            Assert.IsFalse((bool)returning.GetValue(unit));
        }

        // 전장 밖(격자 가장자리 칸)과 칸 이동·제거까지, 전원을 훑은 것과 같은 유닛을 같은 순서로 찾는다.
        [TestCase(8f)]
        [TestCase(120f)]
        public void Grid_FindsSameUnitsInSameOrder_AsFullScan(float extent)
        {
            var random = new System.Random(7);
            Vector2 Point() => new((float)(random.NextDouble() * 2 - 1) * extent, (float)(random.NextDouble() * 2 - 1) * extent);
            var grid = new UnitCrowdGrid();
            var positions = new Vector2?[150]; // 처음 잡아 둔 크기보다 많게
            for (var i = 0; i < positions.Length; i++)
            {
                positions[i] = Point();
                Assert.AreEqual(i, grid.Add(positions[i].Value));
            }
            for (var step = 0; step < 600; step++)
            {
                var id = random.Next(positions.Length);
                if (step % 10 == 0)
                {
                    positions[id] = null;
                    grid.Remove(id);
                }
                else if (positions[id].HasValue)
                {
                    positions[id] = step % 3 == 0 ? Point() : positions[id].Value + Point() * 0.05f;
                    grid.Move(id, positions[id].Value);
                }
                var center = step % 2 == 0 ? Point() : positions[id] ?? Point();
                var radius = step % 4 == 0 ? 0.5f : 2.6f;
                var expected = Enumerable.Range(0, positions.Length).Where(i => positions[i].HasValue && (positions[i].Value - center).sqrMagnitude <= radius * radius);
                CollectionAssert.AreEqual(expected.ToArray(), grid.FindWithin(center, radius).ToArray());
            }
        }

        [Test]
        public void UnitMovedThisTick_IsSeenAtNewPosition()
        {
            var self = Registered(0f, 0f, true);
            var mover = Unit(10f, 0f, false, speed: 950f);
            crowd.Register(mover);
            crowd.BeginTick(0.01f);
            mover.Tick(0.01f, new List<IDamageable> { self }, new List<IBattleCombatant>());
            crowd.UpdatePosition(mover);
            Assert.Less(mover.Position.x, 1f);
            Assert.Less(crowd.ComputePushVelocity(self, self.Position).x, 0f, "같은 틱에 먼저 움직인 유닛에게 바로 밀린다");
        }

        // 루프가 유닛마다 위치 갱신을 빠뜨려도 다음 틱 시작에 맞춰져 다른 테스트로는 드러나지 않는다.
        [TestCase(true)]
        [TestCase(false)]
        public void Loop_LaterUnit_SeesUnitMovedEarlierInSameTick(bool moverIsAlly)
        {
            var mover = Unit(10f, 0f, moverIsAlly, speed: 950f);
            var later = Unit(0f, 0f, false);
            var loop = moverIsAlly ? Loop(new[] { mover }, new[] { later }) : Loop(new[] { Unit(-1f, 0f, true) }, new[] { mover, later });
            loop.Tick(0.01f);
            Assert.Less(mover.Position.x, 1f);
            Assert.Less(later.Position.x, 0f, "같은 틱에 바로 밀린다");
        }

        [Test]
        public void PushRadius_IsShorterThanEveryAttackRange()
        {
            var characters = AssetDatabase.LoadAssetAtPath<CharacterStatsTableAsset>(TableAssetPaths.CharacterStatsTable).Entries.Select(e => e.Range);
            var enemies = AssetDatabase.LoadAssetAtPath<EnemyStatsTableAsset>(TableAssetPaths.EnemyStatsTable).Entries.Select(e => e.Range);
            Assert.Greater(characters.Concat(enemies).Min(), UnitCrowdTuning.PushRadius, "사거리가 더 짧으면 밀려서 공격하지 못한다");
        }
    }
}
