using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>설계 126 §5.4 - 시뮬레이션 타격 값(타격 지연·공격 길이)은 Override Controller의 공격 클립에서 읽는다.</summary>
    public class UnitAttackTimingReaderTests
    {
        private readonly List<Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        private AnimationClip Clip(string name, float length, params AnimationEvent[] events)
        {
            var clip = new AnimationClip { name = name };
            created.Add(clip);
            if (length > 0f)
            {
                var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
                // 내보내기와 같은 규칙 - 끝 키를 1프레임 앞에 둬 clip.length = length(UnitClipTimeline 참조).
                clip.frameRate = 60f;
                AnimationUtility.SetObjectReferenceCurve(clip, binding, new[]
                {
                    new ObjectReferenceKeyframe { time = 0f },
                    new ObjectReferenceKeyframe { time = length - 1f / 60f },
                });
            }
            AnimationUtility.SetAnimationEvents(clip, events);
            return clip;
        }

        private static AnimationEvent Event(string function, float time) => new() { functionName = function, time = time };

        // 공용 컨트롤러와 같은 모양 - 상태 3개, 각 상태 Motion은 자리표시 클립(이름 UnitBase_<상태>).
        private AnimatorController BaseController()
        {
            var controller = new AnimatorController { name = "UnitBase" };
            created.Add(controller);
            controller.AddLayer("Base");
            foreach (var state in new[] { UnitAnimatorNames.Idle, UnitAnimatorNames.Walk, UnitAnimatorNames.Attack })
                controller.layers[0].stateMachine.AddState(state).motion = Clip(UnitAnimatorNames.PlaceholderClipName(state), 0f);
            return controller;
        }

        private AnimatorOverrideController Override(AnimationClip attack)
        {
            var baseController = BaseController();
            var aoc = new AnimatorOverrideController(baseController);
            created.Add(aoc);
            if (attack != null) aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Attack)] = attack;
            return aoc;
        }

        [Test]
        public void Read_HitEventAndLength()
        {
            var timing = UnitAttackTimingReader.Read(Override(Clip("Archer_Attack", 1.164f, Event("Hit", 0.5f))));
            Assert.AreEqual(0.5f, timing.HitDelay, 1e-4f);
            Assert.AreEqual(1.164f, timing.Duration, 1e-4f);
        }

        [Test]
        public void Read_NoEvent_ImmediateHitButKeepsDuration()
        {
            var timing = UnitAttackTimingReader.Read(Override(Clip("Attack", 0.8f)));
            Assert.AreEqual(0f, timing.HitDelay);
            Assert.AreEqual(0.8f, timing.Duration, 1e-4f);
        }

        [Test]
        public void Read_UsesFirstHitEventOnly()
        {
            var timing = UnitAttackTimingReader.Read(Override(Clip("Attack", 1f, Event("Other", 0.1f), Event("Hit", 0.3f), Event("Hit", 0.6f))));
            Assert.AreEqual(0.3f, timing.HitDelay, 1e-4f, "Hit 이름만, 그중 첫 번째");
        }

        [Test]
        public void Read_AttackSlotNotOverridden_ReturnsDefault()
        {
            var timing = UnitAttackTimingReader.Read(Override(null));
            Assert.AreEqual(0f, timing.HitDelay);
            Assert.AreEqual(0f, timing.Duration, "자리표시 클립은 그림 없는 유닛과 같다");
        }

        [Test]
        public void Read_Null_ReturnsDefault()
        {
            var timing = UnitAttackTimingReader.Read(null);
            Assert.AreEqual(0f, timing.Duration);
        }
    }
}
