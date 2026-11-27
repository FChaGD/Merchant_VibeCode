using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 설계 124 §5.1 - 공격 시작과 타격을 나눈다. 공격 클립의 타격 프레임까지 시간만큼 피해를 늦추고, 그 사이 대상이 사라지면
    /// 헛손질(쿨타임은 소모)한다. 그림 없는 유닛(지연 0)은 같은 틱에 피해 - 기존 동작 회귀 방지.
    /// </summary>
    public class BattleUnitAttackTimingTests
    {
        private const float Step = 0.05f;

        private sealed class FakeTarget : IDamageable
        {
            public Vector2 Position { get; set; }
            public bool IsAlive { get; set; } = true;
            public float Defense => 0f;
            public float MaxHp => 1000f;
            public float CurrentHp => MaxHp - DamageTaken;
            public float Attack => 0f;
            public float Range => 0f;
            public Sprite Icon => null;
            public float DamageTaken { get; private set; }
            public event Action OnDied { add { } remove { } }
            public event Action<float> OnDamaged { add { } remove { } }
            public void TakeDamage(float amount, IBattleCombatant attacker) => DamageTaken += amount;
        }

        private static UnitSpriteAnimationSet AttackSet(float[] seconds, int hitIndex)
        {
            var set = ScriptableObject.CreateInstance<UnitSpriteAnimationSet>();
            set.SetClips(new List<UnitSpriteClip>
            {
                new(UnitSpriteClipNames.Idle, new Sprite[1], new[] { 0.5f }, true),
                new(UnitSpriteClipNames.Attack, new Sprite[seconds.Length], seconds, false, new[] { hitIndex }),
            });
            return set;
        }

        // 검사 채택 타이밍(설계 124 §5.1) - 타격 프레임(인덱스 2) 전까지 0.333초.
        private static UnitSpriteAnimationSet SwordSet() =>
            AttackSet(new[] { 0.083f, 0.25f, 0.083f, 0.167f, 0.083f, 0.083f, 0.083f }, 2);

        // 진영 생성부와 같은 방식 - 그림 세트에서 공격 타이밍 값만 뽑아 넘긴다(검진 #1, 시뮬레이션은 그림 데이터 형식을 모른다).
        private static BattleCharacterUnit Unit(UnitSpriteAnimationSet set) =>
            new(Vector2.zero, isAlly: true, new BattleUnitStats(100f, 10f, 0f, 3f, 1f, 1.5f, 0f), new PlaceholderDamageFormula(),
                new PartyMorale(), new MoraleWaveCoordinator(0f), new LinearScanUnitSpatialQuery(), 0f, animationSet: set,
                attackTiming: UnitSpriteAnimationSet.AttackTimingOf(set));

        private sealed class Recorder
        {
            public readonly List<string> Events = new();
            public int Started, Attacked;

            public Recorder(BattleCharacterUnit unit)
            {
                unit.OnAttackStarted += _ => { Started++; Events.Add("Started"); };
                unit.OnAttacked += _ => { Attacked++; Events.Add("Attacked"); };
            }
        }

        private static float Run(BattleCharacterUnit unit, FakeTarget target, float from, float until)
        {
            var targets = new List<IDamageable> { target };
            var none = Array.Empty<IBattleCombatant>();
            var t = from;
            while (t < until - 0.0001f)
            {
                unit.Tick(Step, targets, none);
                t += Step;
            }
            return t;
        }

        [Test]
        public void NoAttackClip_DamageSameTick_StartedBeforeAttacked()
        {
            var unit = Unit(null);
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };
            var rec = new Recorder(unit);

            Run(unit, target, 0f, Step);

            Assert.Greater(target.DamageTaken, 0f);
            CollectionAssert.AreEqual(new[] { "Started", "Attacked" }, rec.Events);
        }

        [Test]
        public void HitDelay_NoDamageBeforeDelay_DamageAtDelay()
        {
            var unit = Unit(SwordSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };
            var rec = new Recorder(unit);

            var t = Run(unit, target, 0f, 0.3f);
            Assert.AreEqual(1, rec.Started);
            Assert.AreEqual(0f, target.DamageTaken);

            Run(unit, target, t, 0.45f);
            Assert.Greater(target.DamageTaken, 0f);
            Assert.AreEqual(1, rec.Attacked);
        }

        [Test]
        public void TargetDiesDuringWindup_NoDamage_CooldownConsumed()
        {
            var unit = Unit(SwordSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };
            var rec = new Recorder(unit);

            var t = Run(unit, target, 0f, 0.1f);
            target.IsAlive = false;
            t = Run(unit, target, t, 0.5f);
            Assert.AreEqual(0f, target.DamageTaken);
            Assert.AreEqual(0, rec.Attacked);

            target.IsAlive = true;
            t = Run(unit, target, t, 1.0f);
            Assert.AreEqual(1, rec.Started, "쿨타임은 공격 시작에 소모돼 1초 전엔 다음 공격이 없다");

            Run(unit, target, t, 1.6f);
            Assert.AreEqual(2, rec.Started);
        }

        [Test]
        public void TargetLeavesRangeBeforeHit_Whiff()
        {
            var unit = Unit(SwordSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };
            var rec = new Recorder(unit);

            var t = Run(unit, target, 0f, 0.1f);
            target.Position = new Vector2(3f, 0f);
            Run(unit, target, t, 0.45f);

            Assert.AreEqual(1, rec.Started);
            Assert.AreEqual(0f, target.DamageTaken);
            Assert.AreEqual(0, rec.Attacked);
        }

        [Test]
        public void IntervalCountsFromAttackStart()
        {
            var unit = Unit(SwordSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };
            var rec = new Recorder(unit);

            // 시작 0.05·1.1·2.15초(0.05초 누적 오차로 한 틱씩 밀림), 세 번째 타격은 +0.35초 - 2.6초면 시작·타격 모두 3회, 네 번째 시작(약 3.2초) 전
            Run(unit, target, 0f, 2.6f);

            Assert.AreEqual(3, rec.Started);
            Assert.AreEqual(3, rec.Attacked);
        }

        // ===== 설계 125: 공격 중 이동 정지·도주 모션 캔슬 =====

        // 검사 타이밍 클립(SwordSet): 공격 길이 0.832초, 타격 0.333초. 첫 공격은 0.05초 틱에 시작 → 타격 약 0.4초, 끝 약 0.88초.

        // 예비 동작이 딜레이(0.25초)보다 긴 클립 - 타격 0.5초, 길이 0.8초.
        private static UnitSpriteAnimationSet LongWindupSet() => AttackSet(new[] { 0.5f, 0.3f }, 1);

        // 타격 0.1초, 길이 0.2초 - 딜레이보다 먼저 끝나는 클립.
        private static UnitSpriteAnimationSet ShortClipSet() => AttackSet(new[] { 0.1f, 0.1f }, 1);

        private sealed class CancelRecorder
        {
            public int Canceled;
            public CancelRecorder(BattleCharacterUnit unit) => unit.OnAttackCanceled += () => Canceled++;
        }

        [Test]
        public void AttackLock_NoAiMovementUntilClipEnds()
        {
            var unit = Unit(SwordSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };

            var t = Run(unit, target, 0f, Step); // 공격 시작
            target.Position = new Vector2(3f, 0f);
            var start = unit.Position;
            t = Run(unit, target, t, 0.75f);
            Assert.AreEqual(start, unit.Position, "공격 중에는 접근 이동하지 않는다");

            Run(unit, target, t, 1.0f);
            Assert.Greater(unit.Position.x, start.x, "공격이 끝나면 접근 이동 재개");
        }

        [Test]
        public void NoAttackClip_MovesImmediately()
        {
            var unit = Unit(null);
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };

            var t = Run(unit, target, 0f, Step);
            target.Position = new Vector2(3f, 0f);
            var start = unit.Position;
            Run(unit, target, t, 0.2f);
            Assert.Greater(unit.Position.x, start.x);
        }

        [Test]
        public void FleeAfterHit_WaitsForClipEnd()
        {
            var unit = Unit(SwordSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };

            var t = Run(unit, target, 0f, 0.45f); // 타격 후(0.4초)
            Assert.Greater(target.DamageTaken, 0f);
            unit.DecideFlee();
            var start = unit.Position;
            t = Run(unit, target, t, 0.8f);
            Assert.AreEqual(start, unit.Position, "공격 애니메이션 끝까지 제자리");

            Run(unit, target, t, 1.1f);
            Assert.AreNotEqual(start, unit.Position, "공격이 끝나면 도주 이동");
        }

        [Test]
        public void FleeBeforeHit_CancelsAfterDelay()
        {
            var unit = Unit(LongWindupSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };
            var canceled = new CancelRecorder(unit);

            var t = Run(unit, target, 0f, 0.1f); // 예비 동작 중(타격 0.55초 예정)
            unit.DecideFlee();
            var start = unit.Position;
            t = Run(unit, target, t, 0.3f);
            Assert.AreEqual(start, unit.Position, "딜레이 동안 제자리");
            Assert.AreEqual(0, canceled.Canceled);

            Run(unit, target, t, 0.6f);
            Assert.AreEqual(1, canceled.Canceled);
            Assert.AreEqual(0f, target.DamageTaken, "취소된 공격은 피해 없음");
            Assert.AreNotEqual(start, unit.Position, "취소 후 도주 이동");
        }

        [Test]
        public void FleeHitWithinDelay_DamageAndWaitsForClipEnd()
        {
            var unit = Unit(SwordSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };
            var canceled = new CancelRecorder(unit);

            var t = Run(unit, target, 0f, 0.25f); // 타격 0.4초 예정 - 딜레이(0.25초) 안
            unit.DecideFlee();
            var start = unit.Position;
            t = Run(unit, target, t, 0.8f);
            Assert.Greater(target.DamageTaken, 0f, "딜레이 안에 타격 프레임에 도달하면 피해");
            Assert.AreEqual(0, canceled.Canceled);
            Assert.AreEqual(start, unit.Position, "피해가 나면 공격 끝까지 제자리");

            Run(unit, target, t, 1.1f);
            Assert.AreNotEqual(start, unit.Position);
        }

        [Test]
        public void FleeNearClipEnd_FleesAtClipEnd()
        {
            var unit = Unit(ShortClipSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };

            var t = Run(unit, target, 0f, 0.15f); // 길이 0.2초 클립의 끝 직전
            unit.DecideFlee();
            var start = unit.Position;
            Run(unit, target, t, 0.35f); // 딜레이(0.25초)가 끝나기 전
            Assert.AreNotEqual(start, unit.Position, "공격이 딜레이보다 먼저 끝나면 그때 도주");
        }

        // ===== 검진 #1: 공격 타이밍 값 분리 =====

        [Test]
        public void AttackTimingOf_ReadsHitDelayAndDuration()
        {
            var timing = UnitSpriteAnimationSet.AttackTimingOf(SwordSet());
            Assert.AreEqual(0.333f, timing.HitDelay, 0.0001f);
            Assert.AreEqual(0.832f, timing.Duration, 0.0001f);
        }

        [Test]
        public void AttackTimingOf_NullSet_IsZero()
        {
            var timing = UnitSpriteAnimationSet.AttackTimingOf(null);
            Assert.AreEqual(0f, timing.HitDelay);
            Assert.AreEqual(0f, timing.Duration);
        }

        [Test]
        public void AnimationSetWithoutTiming_DoesNotDelayHit()
        {
            // 그림 세트는 표시용 힌트일 뿐 - 타이밍 값을 넘기지 않으면 판정은 즉시 피해(시뮬레이션이 세트를 읽지 않는다).
            var unit = new BattleCharacterUnit(Vector2.zero, isAlly: true, new BattleUnitStats(100f, 10f, 0f, 3f, 1f, 1.5f, 0f), new PlaceholderDamageFormula(),
                new PartyMorale(), new MoraleWaveCoordinator(0f), new LinearScanUnitSpatialQuery(), 0f, animationSet: SwordSet());
            var target = new FakeTarget { Position = new Vector2(1f, 0f) };

            Run(unit, target, 0f, Step);
            Assert.Greater(target.DamageTaken, 0f);
        }
    }
}
