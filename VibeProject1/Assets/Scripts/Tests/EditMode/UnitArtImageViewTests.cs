using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 정비창 그림 표시의 재사용 회귀(2026-11-30, Field 재배치 두 번째 이동부터 걷기 대신 대기). 풀에서 숨겨지면 Animator가 기본 상태로 돌아가는데,
    /// 표시 쪽이 직전 상태를 기억해 같은 상태 Play를 무시했다. EditMode에서는 OnDisable이 자동으로 불리지 않아 리플렉션으로 부른다.
    /// </summary>
    public class UnitArtImageViewTests
    {
        private readonly List<Object> created = new();
        private UnitArtImageView view;
        private Animator animator;

        [SetUp]
        public void SetUp() => view = UnitArtTestFixtures.CreateArtView(null, out animator);

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(view.gameObject);
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void Play_SameStateAfterDisable_PlaysAgain()
        {
            var controller = UnitArtTestFixtures.MakeController(created);
            view.Play(controller, default, UnitAnimState.Walk, UnitFacingSide.Right);
            // 숨김 때 Animator가 기본 상태(대기)로 돌아가는 것을 흉내 낸다(EditMode는 비활성화 재설정이 일어나지 않는다).
            animator.Play(UnitAnimatorNames.Idle, 0, 0f);
            animator.Update(0f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(UnitAnimatorNames.Idle), "전제: 대기로 돌아감");

            typeof(UnitArtImageView).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(view, null);
            view.Play(controller, default, UnitAnimState.Walk, UnitFacingSide.Right);
            animator.Update(0f);

            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(UnitAnimatorNames.Walk), "숨겨졌다 다시 보이면 걷기를 다시 건다");
        }
    }
}
