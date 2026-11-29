using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 풀에서 재사용되는 전투 뷰의 바인딩 대칭(Docs/Refactor/2026-10-26_씬전용.md A-2, 적용 조건 ①) - 반환(Unbind) 뒤에는 이전 유닛 이벤트에
    /// 반응하지 않고, 사망 연출 뒤 다시 바인딩하면 색·크기가 새 유닛 기준으로 돌아와야 한다.
    /// </summary>
    public class BattleUnitViewLifecycleTests
    {
        private sealed class FakeUnit : IBattleCombatant
        {
            public FakeUnit(bool isAlly, float maxHp) { IsAlly = isAlly; MaxHp = maxHp; CurrentHp = maxHp; }
            public Vector2 Position => Vector2.zero;
            public bool IsAlive { get; set; } = true;
            public float Defense => 0f;
            public float MaxHp { get; }
            public float CurrentHp { get; set; }
            public float Attack => 0f;
            public float Range => 0f;
            public Sprite Icon => null;
            public bool IsAlly { get; }
            public bool IsFleeing => false;
            public Vector2 FleeVelocity => Vector2.zero;
            public RuntimeAnimatorController AnimatorController { get; set; }
            public IDamageable CurrentTarget => null;
            public string RoleGroup => null;
            public string Positioning => null;
            public IReadOnlyCollection<IDamageable> RecognizedEnemies => Array.Empty<IDamageable>();
            public Vector2? DebugMoveTarget => null;
            public event Action OnDied;
            public event Action<float> OnDamaged;
            public event Action OnFled;
            public event Action<IDamageable> OnAttacked { add { } remove { } }
            public event Action<IDamageable> OnAttackStarted;
            public event Action OnAttackCanceled;
            public void TakeDamage(float amount, IBattleCombatant attacker) { }
            public void ReceiveMoraleWave(float delta) { }
            public void NotifyKilledEnemy() { }
            public void Tick(float deltaTime, IReadOnlyList<IDamageable> targets, IReadOnlyList<IBattleCombatant> sameSideUnits) { }
            public void RaiseDied() { IsAlive = false; OnDied?.Invoke(); }
            public void RaiseDamaged() => OnDamaged?.Invoke(1f);
            public void RaiseAttackStarted() => OnAttackStarted?.Invoke(null);
            public void RaiseAttackCanceled() => OnAttackCanceled?.Invoke();
            public int AttackSubscribers => (OnAttackStarted?.GetInvocationList().Length ?? 0) + (OnAttackCanceled?.GetInvocationList().Length ?? 0);
            public int Subscribers => (OnDied?.GetInvocationList().Length ?? 0) + (OnDamaged?.GetInvocationList().Length ?? 0) + (OnFled?.GetInvocationList().Length ?? 0);
        }

        private GameObject go;
        private BattleCharacterUnitView view;
        private SpriteRenderer body;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("View", typeof(SpriteRenderer));
            body = go.GetComponent<SpriteRenderer>();
            view = go.AddComponent<BattleCharacterUnitView>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(go);
            foreach (var o in created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void Unbind_StopsReactingToUnitEvents()
        {
            var unit = new FakeUnit(isAlly: true, maxHp: 100f);
            view.Bind(unit, null);
            Assert.AreEqual(3, unit.Subscribers, "피격·사망·도주를 구독한다");

            view.Unbind();
            Assert.AreEqual(0, unit.Subscribers);
            var color = body.color;
            var scale = go.transform.localScale;
            unit.RaiseDamaged();
            unit.RaiseDied();
            Assert.AreEqual(color, body.color);
            Assert.AreEqual(scale, go.transform.localScale);
        }

        [Test]
        public void CharacterView_Rebind_AfterDeath_RestoresVisuals()
        {
            var first = new FakeUnit(isAlly: false, maxHp: 100f);
            view.Bind(first, null);
            first.RaiseDied(); // 사망 틴트 + 1.1배
            view.Unbind();

            var second = new FakeUnit(isAlly: true, maxHp: 100f);
            view.Bind(second, null);
            Assert.AreEqual(new Color(0.3f, 0.5f, 1f, 1f), body.color, "아군 진영 색·알파 1로 돌아온다");
            Assert.AreEqual(Vector3.one * 0.6f, go.transform.localScale, "크기는 새 유닛 기준(MaxHp 100 → 0.6)");
        }

        // ===== 설계 123 §5.4·126 §5.3 - 컨트롤러가 있으면 그림 전용 자식 렌더러(+Animator)로 표시, 없으면 기존 도형 =====

        private readonly List<UnityEngine.Object> created = new();

        private static void SetField(object target, string name, object value) =>
            typeof(BattleCharacterUnitView).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(target, value);

        private (SpriteRenderer art, Animator animator) AttachArt(bool withAnimator = true)
        {
            var artGo = new GameObject("ArtBody", typeof(SpriteRenderer));
            artGo.transform.SetParent(go.transform, false);
            var art = artGo.GetComponent<SpriteRenderer>();
            SetField(view, "artRenderer", art);
            Animator animator = null;
            if (withAnimator)
            {
                animator = artGo.AddComponent<Animator>();
                artGo.AddComponent<UnitAnimationEventReceiver>();
                SetField(view, "artAnimator", animator);
            }
            return (art, animator);
        }

        private AnimationClip Clip(string name, float length)
        {
            var clip = new AnimationClip { name = name, frameRate = 60f };
            created.Add(clip);
            if (length > 0f)
                AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), new[]
                {
                    new ObjectReferenceKeyframe { time = 0f },
                    new ObjectReferenceKeyframe { time = length - 1f / 60f },
                });
            return clip;
        }

        // 공용 컨트롤러와 같은 모양(상태 3개, 자리표시 클립) + 캐릭터 Override. attackSeconds 0이면 공격 슬롯을 비워 둔다(공격 그림 없음).
        private AnimatorOverrideController MakeController(float attackSeconds)
        {
            var baseController = new AnimatorController { name = "UnitBase" };
            created.Add(baseController);
            baseController.AddLayer("Base");
            foreach (var state in new[] { UnitAnimatorNames.Idle, UnitAnimatorNames.Walk, UnitAnimatorNames.Attack })
                baseController.layers[0].stateMachine.AddState(state).motion = Clip(UnitAnimatorNames.PlaceholderClipName(state), 0f);
            var aoc = new AnimatorOverrideController(baseController);
            created.Add(aoc);
            aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Idle)] = Clip("Idle", 0.5f);
            if (attackSeconds > 0f) aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Attack)] = Clip("Attack", attackSeconds);
            return aoc;
        }

        private UnitAnimState AnimState =>
            ((UnitAnimationStateTracker)typeof(BattleCharacterUnitView).GetField("animState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(view)).Current;

        [Test]
        public void Bind_WithController_EnablesArtAndDisablesRoot()
        {
            var (art, animator) = AttachArt();
            var controller = MakeController(1f);
            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = controller }, null);

            Assert.IsFalse(body.enabled);
            Assert.IsTrue(art.enabled);
            Assert.AreEqual(Color.white, art.color, "진영 색을 곱하지 않는다(기획 122 5-1)");
            Assert.AreEqual(1f, art.transform.lossyScale.y, 1e-4f, "그림 높이 1m");
            Assert.AreSame(controller, animator.runtimeAnimatorController);
            Assert.IsTrue(animator.enabled);
            Assert.AreEqual(1f, animator.speed);
            Assert.AreEqual(UnitAnimState.Idle, AnimState);
        }

        [Test]
        public void Rebind_WithoutController_RestoresRoot()
        {
            var (art, animator) = AttachArt();
            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f) }, null);
            view.Unbind();
            Assert.IsFalse(art.enabled, "반환 시 그림을 끈다");
            Assert.AreEqual(0f, animator.speed, "반환 시 Animator 정지");

            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f), null);
            Assert.IsTrue(body.enabled);
            Assert.IsFalse(art.enabled);
            Assert.IsFalse(animator.enabled, "그림 없는 유닛에 재사용되면 Animator를 끈다");
            Assert.AreEqual(new Color(0.3f, 0.5f, 1f, 1f), body.color);
        }

        [Test]
        public void Bind_WithController_ButNoAnimator_FallsBackToRoot()
        {
            AttachArt(withAnimator: false);
            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f) }, null);
            Assert.IsTrue(body.enabled, "Animator가 없는 옛 프리팹이면 기존 표시");
        }

        // ===== 설계 124 §5.3·125 §5.2 - 공격 재생·취소(재생 규칙 자체는 UnitAnimationStateTrackerTests) =====

        [Test]
        public void AttackStarted_SwitchesToAttack()
        {
            AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f) };
            view.Bind(unit, null);

            unit.RaiseAttackStarted();
            Assert.AreEqual(UnitAnimState.Attack, AnimState);
        }

        [Test]
        public void AttackCanceled_ReturnsToIdle()
        {
            AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f) };
            view.Bind(unit, null);

            unit.RaiseAttackStarted();
            unit.RaiseAttackCanceled();
            Assert.AreEqual(UnitAnimState.Idle, AnimState);
        }

        [Test]
        public void ControllerWithoutAttack_IgnoresAttackStarted()
        {
            AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(0f) };
            view.Bind(unit, null);

            unit.RaiseAttackStarted();
            Assert.AreEqual(UnitAnimState.Idle, AnimState);
        }

        [Test]
        public void Died_FreezesAnimator()
        {
            var (_, animator) = AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f) };
            view.Bind(unit, null);

            unit.RaiseDied();
            Assert.AreEqual(0f, animator.speed, "사망 시 현재 프레임에서 정지(설계 124)");
        }

        [Test]
        public void Unbind_UnsubscribesAttackEvents_AndRebindStartsIdle()
        {
            var (_, animator) = AttachArt();
            var controller = MakeController(1f);
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = controller };
            view.Bind(unit, null);
            Assert.AreEqual(2, unit.AttackSubscribers);
            unit.RaiseAttackStarted();

            view.Unbind();
            Assert.AreEqual(0, unit.AttackSubscribers);

            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = controller }, null);
            Assert.AreEqual(UnitAnimState.Idle, AnimState, "공격 재생 중 반환돼도 다음 바인딩은 대기부터");
            Assert.AreEqual(1f, animator.speed, "다시 바인딩하면 재생 재개");
        }
    }
}
