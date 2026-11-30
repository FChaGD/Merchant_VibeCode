using System.Linq;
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
            public Vector2 Position { get; set; }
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
            public UnitArtFacings ArtFacings { get; set; }
            public bool IsRanged { get; set; }
            public UnitProjectileArt ProjectileArt => null;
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
            public void RaiseAttackStarted(IDamageable target = null) => OnAttackStarted?.Invoke(target);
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

        // 공용 컨트롤러와 같은 모양(상태 5개, 자리표시 클립) + 캐릭터 Override. attackSeconds 0이면 공격 슬롯을 비워 둔다(공격 그림 없음).
        // left/right = 방향별 전용 공격 클립 유무(설계 127).
        private AnimatorOverrideController MakeController(float attackSeconds, bool left = false, bool right = false)
        {
            var baseController = new AnimatorController { name = "UnitBase" };
            created.Add(baseController);
            baseController.AddLayer("Base");
            foreach (var state in UnitAnimatorNames.States)
                baseController.layers[0].stateMachine.AddState(state).motion = Clip(UnitAnimatorNames.PlaceholderClipName(state), 0f);
            var aoc = new AnimatorOverrideController(baseController);
            created.Add(aoc);
            aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Idle)] = Clip("Idle", 0.5f);
            if (attackSeconds > 0f) aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Attack)] = Clip("Attack", attackSeconds);
            if (left) aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.AttackLeft)] = Clip("AttackLeft", attackSeconds);
            if (right) aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.AttackRight)] = Clip("AttackRight", attackSeconds);
            return aoc;
        }

        // 방향 전용 클립(Idle_Left 등)을 이름으로 더 끼운 컨트롤러(설계 129). Walk는 항상 끼운다.
        private AnimatorOverrideController MakeControllerWith(params string[] extraStates)
        {
            var aoc = MakeController(1f, extraStates.Contains(UnitAnimatorNames.AttackLeft), extraStates.Contains(UnitAnimatorNames.AttackRight));
            aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Walk)] = Clip("Walk", 0.5f);
            foreach (var state in extraStates)
                if (!UnitAnimatorNames.IsAttack(state)) aoc[UnitAnimatorNames.PlaceholderClipName(state)] = Clip(state, 0.5f);
            return aoc;
        }

        private void Tick(float deltaTime) =>
            typeof(BattleCharacterUnitView).GetMethod("TickAnimation", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new[] { typeof(float) }, null)
                .Invoke(view, new object[] { deltaTime });

        private UnitDirectionalClip PlayingClip =>
            (UnitDirectionalClip)typeof(BattleCharacterUnitView).GetField("playingClip", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(view);

        // 왼쪽으로 0.05m씩 이동하며 n번 틱한다.
        private void WalkLeft(FakeUnit unit, int steps)
        {
            for (var i = 0; i < steps; i++)
            {
                unit.Position += new Vector2(-0.05f, 0f);
                Tick(0.1f);
            }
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
    
        // ===== 설계 127 §5.3 - 공격 방향 반전(선택 규칙 자체는 UnitDirectionalClipRuleTests) =====

        private (FakeUnit unit, SpriteRenderer art) BindArcherLike(UnitArtFacing facing, bool left = false, bool right = false)
        {
            var (art, _) = AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f, left, right), ArtFacings = new UnitArtFacings(UnitArtFacing.Front, UnitArtFacing.Front, facing), Position = Vector2.zero };
            view.Bind(unit, null);
            return (unit, art);
        }

        private static FakeUnit TargetAt(float x) => new(isAlly: false, maxHp: 100f) { Position = new Vector2(x, 1f) };

        [Test]
        public void Attack_LeftFacingBase_RightTarget_Flips()
        {
            var (unit, art) = BindArcherLike(UnitArtFacing.Left);
            unit.RaiseAttackStarted(TargetAt(2f));
            Assert.IsTrue(art.flipX, "왼쪽으로 쏘는 그림 + 오른쪽 대상 = 반전(궁수)");
            Assert.AreEqual(UnitFacingSide.Right, view.LastAttackSide);
            Assert.IsTrue(view.LastAttackFlipped);
        }

        [Test]
        public void Attack_LeftFacingBase_LeftTarget_NoFlip()
        {
            var (unit, art) = BindArcherLike(UnitArtFacing.Left);
            unit.RaiseAttackStarted(TargetAt(-2f));
            Assert.IsFalse(art.flipX);
            Assert.AreEqual(UnitFacingSide.Left, view.LastAttackSide);
        }

        [Test]
        public void Attack_FrontFacingBase_NeverFlips()
        {
            var (unit, art) = BindArcherLike(UnitArtFacing.Front);
            unit.RaiseAttackStarted(TargetAt(2f));
            Assert.IsFalse(art.flipX, "검사·도적 현행 유지");
            unit.RaiseAttackStarted(TargetAt(-2f));
            Assert.IsFalse(art.flipX);
        }

        [Test]
        public void Attack_OppositeDedicatedClip_Flips()
        {
            var (unit, art) = BindArcherLike(UnitArtFacing.Front, left: true);
            unit.RaiseAttackStarted(TargetAt(2f));
            Assert.IsTrue(art.flipX, "오른쪽 전용 없음 → 왼쪽 전용 반전");
        }

        [Test]
        public void Attack_NullTarget_TreatedAsRight()
        {
            var (unit, art) = BindArcherLike(UnitArtFacing.Left);
            unit.RaiseAttackStarted();
            Assert.AreEqual(UnitFacingSide.Right, view.LastAttackSide);
            Assert.IsTrue(art.flipX);
        }

        [Test]
        public void AttackCanceled_ClearsFlip()
        {
            var (unit, art) = BindArcherLike(UnitArtFacing.Left);
            unit.RaiseAttackStarted(TargetAt(2f));
            unit.RaiseAttackCanceled();
            Assert.IsFalse(art.flipX, "대기·이동은 반전하지 않는다");
        }

        [Test]
        public void Unbind_ClearsFlip_AndRebindStartsUnflipped()
        {
            var (unit, art) = BindArcherLike(UnitArtFacing.Left);
            unit.RaiseAttackStarted(TargetAt(2f));
            view.Unbind();
            Assert.IsFalse(art.flipX);
            Assert.IsFalse(view.LastAttackFlipped);

            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f), ArtFacings = new UnitArtFacings(UnitArtFacing.Front, UnitArtFacing.Front, UnitArtFacing.Left) }, null);
            Assert.IsFalse(art.flipX);
        }

        // ===== 설계 129 §5.3 - 대기·걷기 방향 재생(바라보는 방향 규칙 자체는 UnitFacingTrackerTests) =====

        private (FakeUnit unit, SpriteRenderer art) BindWalker(UnitArtFacings facings, params string[] extraStates)
        {
            var (art, _) = AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeControllerWith(extraStates), ArtFacings = facings, Position = Vector2.zero };
            view.Bind(unit, null);
            return (unit, art);
        }

        [Test]
        public void Walk_TurnLeft_RightFacingBase_Flips()
        {
            var (unit, art) = BindWalker(new UnitArtFacings(UnitArtFacing.Front, UnitArtFacing.Right, UnitArtFacing.Front));
            WalkLeft(unit, 1);
            Assert.AreEqual(UnitAnimState.Walk, AnimState);
            Assert.IsFalse(art.flipX, "0.05m - 아직 오른쪽");
            WalkLeft(unit, 1);
            Assert.IsTrue(art.flipX, "누적 0.1m - 왼쪽, 오른쪽 그림 기본 걷기 반전");
            Assert.AreEqual(UnitDirectionalClip.Base, PlayingClip);
        }

        [Test]
        public void Walk_TurnLeft_DedicatedClip_SwitchesState()
        {
            var (unit, art) = BindWalker(default, UnitAnimatorNames.WalkLeft);
            WalkLeft(unit, 2);
            Assert.AreEqual(UnitDirectionalClip.Left, PlayingClip, "Walk_Left 전용 클립");
            Assert.IsFalse(art.flipX);
        }

        [Test]
        public void Walk_AllFront_NeverFlips()
        {
            var (unit, art) = BindWalker(default);
            WalkLeft(unit, 5);
            Assert.IsFalse(art.flipX, "검사·궁수·도적 현행(정면) 유지");
        }

        [Test]
        public void AfterLeftAttack_IdleFacesLeft()
        {
            var (unit, _) = BindWalker(default, UnitAnimatorNames.IdleLeft);
            unit.RaiseAttackStarted(TargetAt(-2f));
            unit.RaiseAttackCanceled();
            Assert.AreEqual(UnitAnimState.Idle, AnimState);
            Assert.AreEqual(UnitDirectionalClip.Left, PlayingClip, "왼쪽 공격 뒤 대기 = Idle_Left");
        }

        [Test]
        public void Turn_DuringAttack_DoesNotFlipUntilAttackEnds()
        {
            var (unit, art) = BindWalker(new UnitArtFacings(UnitArtFacing.Right, UnitArtFacing.Right, UnitArtFacing.Front));
            unit.RaiseAttackStarted(TargetAt(2f));
            WalkLeft(unit, 3);
            Assert.IsFalse(art.flipX, "공격 도중 뒤집지 않는다");
            Tick(2f);
            Assert.IsTrue(art.flipX, "공격 끝 - 왼쪽 + 오른쪽 그림 = 반전");
        }
    }
}
