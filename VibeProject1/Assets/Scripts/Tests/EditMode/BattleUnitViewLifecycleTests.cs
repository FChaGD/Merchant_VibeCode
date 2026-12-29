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
            public Vector2 PreviousPosition { get; set; }
            public void CapturePreviousPosition() => PreviousPosition = Position;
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
            public GameObject ArtRig { get; set; }
            public UnitArtFacings ArtFacings { get; set; }
            public bool IsRanged { get; set; }
            public UnitCombatArt Art => new(AnimatorController, ArtFacings, ArtRig, attackEffect: AttackEffect);
            public UnitAttackEffectArt AttackEffect { get; set; }
            public IDamageable CurrentTarget => null;
            public string RoleGroup => null;
            public string Positioning => null;
            public bool IsHealer => false;
            public void ReceiveHeal(float amount) { }
            public IReadOnlyCollection<IDamageable> RecognizedEnemies => Array.Empty<IDamageable>();
            public Vector2? DebugMoveTarget => null;
            public event Action OnDied;
            public event Action<float> OnDamaged;
            public event Action OnFled;
            public event Action<IDamageable> OnAttacked;
            public void RaiseAttacked(IDamageable target) => OnAttacked?.Invoke(target);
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

        private readonly bool depthSorting = BattleOptimization.DepthSorting;
        private readonly bool viewPrewarm = BattleOptimization.ViewPrewarm;

        [TearDown]
        public void TearDown()
        {
            BattleOptimization.DepthSorting = depthSorting;
            BattleOptimization.ViewPrewarm = viewPrewarm;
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

        // ===== 근접 공격 궤적(설계 155 §5.4·§5.5) =====

        private UnitAttackEffectArt EffectArt(int count)
        {
            var sprites = new List<Sprite>();
            for (var i = 0; i < count; i++)
            {
                var texture = new Texture2D(2, 2);
                created.Add(texture);
                var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
                created.Add(sprite);
                sprites.Add(sprite);
            }
            return new UnitAttackEffectArt(sprites);
        }

        private (FakeUnit unit, List<AttackEffectRequest> requests) BindMelee(UnitAttackEffectArt effect, bool ranged = false)
        {
            AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f), AttackEffect = effect, IsRanged = ranged, Position = new Vector2(0f, 1f) };
            view.Bind(unit, null);
            var requests = new List<AttackEffectRequest>();
            view.OnAttackEffectRequested += requests.Add;
            return (unit, requests);
        }

        [Test]
        public void MeleeAttack_RequestsEffect_AtArtNodeAboveAttacker()
        {
            var effect = EffectArt(2);
            var (unit, requests) = BindMelee(effect);
            var art = view.transform.Find("ArtBody");
            var before = art.position; // 찌르기는 공격 즉시 Time.deltaTime만큼 움직인다 - 에디터에 남은 프레임 시간에 따라 결과가 달라지지 않게 먼저 읽는다
            unit.RaiseAttacked(new FakeUnit(false, 100f) { Position = new Vector2(1f, 1f) });

            Assert.AreEqual(1, requests.Count);
            Assert.AreSame(effect, requests[0].Art);
            Assert.AreEqual(before, requests[0].Position, "찌르기 전 그림 노드 자리");
            Assert.AreEqual(art.lossyScale.x, requests[0].Scale, 1e-4f);
        }

        [Test]
        public void AttackEffect_AnyUnitKind_IsDrawnInFrontLayer()
        {
            AttachArt();
            var ally = new GameObject("Ally");
            created.Add(ally);
            var presenter = new BattleViewPresenter();
            presenter.RebindViews(ally.transform, ally.transform, view, null, null, null, null);
            var unit = new FakeUnit(false, 100f) { AnimatorController = MakeController(1f), AttackEffect = EffectArt(1), Position = new Vector2(0f, -20f) };
            presenter.SpawnCharacter(unit, isAlly: false);
            unit.RaiseAttacked(new FakeUnit(true, 100f));

            var effect = ally.GetComponentInChildren<BattleAttackEffectView>();
            Assert.IsNotNull(effect);
            // 자식이 어떤 순서 값을 갖든 층의 순서로 묶여 그려진다.
            Assert.AreEqual(BattleSortingOrder.WorldOverlay, effect.GetComponentInParent<UnityEngine.Rendering.SortingGroup>().sortingOrder);
        }

        private sealed class ExpectedUnits : IExpectedBattleUnitReader
        {
            public readonly List<IReadOnlyList<UnitCombatArt>> Items = new();
            public void CollectExpectedUnits(List<IReadOnlyList<UnitCombatArt>> into) => into.AddRange(Items);
        }

        // 로딩에서 만든 그림(Docs/설계/172번 §8) - 순서가 달라도 같은 그림을 가진 뷰를 골라 전투 시작 때 새로 만들지 않는다.
        [Test]
        public void Prewarm_ThenSpawn_CreatesNoNewRigs([Values] bool enabled)
        {
            AttachArt();
            var ally = new GameObject("Ally");
            created.Add(ally);
            var rigs = new[] { new GameObject("RigA", typeof(Animator)), new GameObject("RigB", typeof(Animator)) };
            created.AddRange(rigs);
            var controller = MakeController(1f);
            var presenter = new BattleViewPresenter();
            presenter.RebindViews(ally.transform, ally.transform, view, null, null, null, null);
            var expected = new ExpectedUnits();
            foreach (var rig in rigs) expected.Items.Add(new[] { new UnitCombatArt(controller, default, rig) });
            BattleOptimization.ViewPrewarm = enabled;

            foreach (var step in presenter.CreatePrewarmSteps(expected)) step();
            Assert.AreEqual(enabled ? 2 : 0, ally.GetComponentsInChildren<BattleCharacterUnitView>(true).Length);
            Assert.AreEqual(0, ally.GetComponentsInChildren<BattleCharacterUnitView>(false).Length, "준비한 뷰는 꺼져 있다");

            foreach (var rig in rigs) presenter.SpawnCharacter(new FakeUnit(true, 100f) { AnimatorController = controller, ArtRig = rig }, isAlly: true);
            Assert.AreEqual(2, ally.GetComponentsInChildren<BattleCharacterUnitView>(false).Length);
            Assert.AreEqual(2, ally.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Rig")), "그림은 유닛마다 하나");
        }

        // 풀이 눕는 대상(Docs/설계/168번 §5) - 쓰러진 유닛은 빠지고 남은 자국은 복원된다.
        [Test]
        public void GrassPushers_FollowFeet_AndExcludeDeadUnits()
        {
            var ally = new GameObject("Ally");
            created.Add(ally);
            var presenter = new BattleViewPresenter();
            presenter.RebindViews(ally.transform, ally.transform, view, null, null, null, null);
            var unit = new FakeUnit(true, 100f) { Position = new Vector2(2f, 1f) };
            presenter.SpawnCharacter(unit, isAlly: true);
            var pushers = new List<GrassPusher>();
            presenter.CollectPushers(pushers);
            Assert.AreEqual(1, pushers.Count);
            Assert.AreEqual(2f, pushers[0].Position.x, 1e-4f);
            Assert.Less(pushers[0].Position.y, 1f, "몸 중심이 아니라 발");

            unit.RaiseDied();
            pushers.Clear();
            presenter.CollectPushers(pushers);
            Assert.AreEqual(0, pushers.Count);
        }

        [Test]
        public void ProtectedView_PushesGrassByBodySize()
        {
            var wagonGo = new GameObject("Wagon", typeof(SpriteRenderer));
            created.Add(wagonGo);
            var wagon = wagonGo.AddComponent<BattleProtectedUnitView>();
            wagon.Bind(new BattleProtectedUnit(new Vector2(3f, 1f), 100f, null, 0.8f, default));
            Assert.AreEqual(new Vector2(3f, 1f), wagon.GrassPusher.Position);
            Assert.AreEqual(0.8f, wagon.GrassPusher.BodyRadius, 1e-4f);
        }

        private sealed class FakeShade : IGroundShade
        {
            public float Value;
            public Vector2 Asked;
            public float ShadeAt(Vector2 worldPosition) { Asked = worldPosition; return Value; }
        }

        // 구름 그늘(Docs/설계/169번 §3) - 발 위치로 판정하고, 풀에 돌아가면 다음 유닛에 남지 않는다.
        [Test]
        public void CharacterView_TakesShadeAtFoot_AndClearsOnUnbind()
        {
            AttachArt();
            var shade = new FakeShade { Value = 0.15f };
            view.Bind(new FakeUnit(true, 100f) { AnimatorController = MakeController(1f), Position = new Vector2(0f, 1f) }, null, null, shade);
            var art = view.transform.Find("ArtBody").GetComponent<SpriteRenderer>();
            var block = new MaterialPropertyBlock();
            art.GetPropertyBlock(block);
            Assert.AreEqual(0.15f, block.GetFloat("_Shade"), 1e-5f);
            Assert.AreEqual(0.5f, shade.Asked.y, 1e-4f, "몸 중심이 아니라 발");
            view.Unbind();
            art.GetPropertyBlock(block);
            Assert.AreEqual(0f, block.GetFloat("_Shade"));
        }

        [Test]
        public void ProtectedView_Shade_DarkensColor_AndWreck()
        {
            var wagonGo = new GameObject("Wagon", typeof(SpriteRenderer));
            created.Add(wagonGo);
            var wagon = new BattleProtectedUnit(new Vector2(0f, 1f), 100f, null, 0.8f, default);
            var renderer = wagonGo.GetComponent<SpriteRenderer>();
            wagonGo.AddComponent<BattleProtectedUnitView>().Bind(wagon);
            var lit = renderer.color;
            wagonGo.GetComponent<BattleProtectedUnitView>().Unbind();
            wagonGo.GetComponent<BattleProtectedUnitView>().Bind(wagon, new FakeShade { Value = 0.3f });
            Assert.AreEqual(lit.linear.r * 0.7f, renderer.color.linear.r, 2e-3f);
            Assert.AreEqual(lit.a, renderer.color.a, 1e-5f);
        }

        // 발밑 그림자(Docs/설계/169번 §4) - 체력 비율로 커진 루트에서도 같은 크기로 발에 놓이고, 다시 쓸 때 하나만 있다.
        [Test]
        public void FootShadow_StaysAtFoot_SameSize_BehindBody([Values] bool byDepth)
        {
            BattleOptimization.DepthSorting = byDepth;
            AttachArt();
            Vector3 size = default;
            foreach (var maxHp in new[] { 70f, 150f })
            {
                view.Bind(new FakeUnit(true, maxHp) { AnimatorController = MakeController(1f), Position = new Vector2(2f, 1f) }, null);
                var shadow = view.transform.Find("FootShadow").GetComponent<SpriteRenderer>();
                if (size != default) Assert.AreEqual(size.x, shadow.transform.lossyScale.x, 1e-4f);
                size = shadow.transform.lossyScale;
                Assert.IsTrue(shadow.bounds.Contains(new Vector3(2f, 0.5f, shadow.transform.position.z)), "발 위치를 덮는다");
                var (order, z) = BattleSortingOrder.At(0.5f, byDepth);
                Assert.AreEqual(byDepth ? order : order - 1, shadow.sortingOrder);
                Assert.AreEqual(z, view.transform.position.z, 1e-6f);
                Assert.AreEqual(byDepth ? z + BattleSortingOrder.DepthStep : 0f, shadow.transform.position.z, 1e-6f);
                Assert.Greater(shadow.color.a, 0f);
                view.Unbind();
            }
            Assert.AreEqual(1, view.transform.Cast<Transform>().Count(child => child.name == "FootShadow"));
        }

        [Test]
        public void ProtectedView_SortsByBottomEdge([Values] bool byDepth)
        {
            BattleOptimization.DepthSorting = byDepth;
            var wagonGo = new GameObject("Wagon", typeof(SpriteRenderer));
            created.Add(wagonGo);
            wagonGo.AddComponent<BattleProtectedUnitView>().Bind(new BattleProtectedUnit(new Vector2(0f, 1f), 100f, null, 0.8f, default));
            var (order, z) = BattleSortingOrder.At(0.2f, byDepth);
            Assert.AreEqual(order, wagonGo.GetComponent<SpriteRenderer>().sortingOrder);
            Assert.AreEqual(z, wagonGo.transform.position.z, 1e-6f);
        }

        [Test]
        public void RangedUnit_DoesNotRequestEffect()
        {
            var (unit, requests) = BindMelee(EffectArt(1), ranged: true);
            unit.RaiseAttacked(new FakeUnit(false, 100f));
            Assert.AreEqual(0, requests.Count);
        }

        [Test]
        public void NoEffectHint_DoesNotRequestEffect()
        {
            var (unit, requests) = BindMelee(null);
            unit.RaiseAttacked(new FakeUnit(false, 100f));
            Assert.AreEqual(0, requests.Count, "프레임 방식·그림 없음");
        }

        [Test]
        public void ReleasedView_NoLongerRaisesEffect()
        {
            var (unit, requests) = BindMelee(EffectArt(1));
            view.Unbind();
            view.Bind(unit, null);
            unit.RaiseAttacked(new FakeUnit(false, 100f));
            Assert.AreEqual(0, requests.Count, "Unbind가 이전 구독을 지운다 - 풀 재사용 뒤 옛 구독자가 받지 않는다");
        }

        [Test]
        public void Effect_PlaysSpritesInOrderThenFadesAndFinishes()
        {
            var effect = EffectArt(2);
            var effectGo = new GameObject("Effect", typeof(SpriteRenderer));
            created.Add(effectGo);
            var effectView = effectGo.AddComponent<BattleAttackEffectView>();
            var renderer = effectGo.GetComponent<SpriteRenderer>();
            BattleAttackEffectView finished = null;
            effectView.Play(new AttackEffectRequest(effect, new Vector3(1f, 2f, 0f), 0.5f, false), v => finished = v);

            Assert.AreSame(effect.Sprites[0], renderer.sprite);
            Assert.AreEqual(new Vector3(1f, 2f, 0f), effectGo.transform.position);
            effectView.Advance(UnitAttackEffectPlayback.FrameSeconds);
            Assert.AreSame(effect.Sprites[1], renderer.sprite);
            effectView.Advance(UnitAttackEffectPlayback.FrameSeconds + UnitAttackEffectPlayback.FadeSeconds * 0.5f);
            Assert.AreEqual(0.5f, renderer.color.a, 0.01f, "마지막 장이 사라지는 중");
            Assert.IsNull(finished);
            effectView.Advance(UnitAttackEffectPlayback.FadeSeconds);
            Assert.AreSame(effectView, finished);
            Assert.IsFalse(effectView.IsPlaying);
        }

        [Test]
        public void Playback_Sample_BeforeHitAndAfterEnd_IsHidden()
        {
            Assert.AreEqual(-1, UnitAttackEffectPlayback.Sample(2, -0.01f).index, "타격 전");
            Assert.AreEqual(-1, UnitAttackEffectPlayback.Sample(2, UnitAttackEffectPlayback.Duration(2)).index, "재생 끝");
            Assert.AreEqual(-1, UnitAttackEffectPlayback.Sample(0, 0f).index, "그림 없음");
            Assert.AreEqual((1, 1f), UnitAttackEffectPlayback.Sample(2, UnitAttackEffectPlayback.FrameSeconds * 1.5f), "둘째 장, 아직 안 사라짐");
            Assert.AreEqual(2 * 0.06f + 0.1f, UnitAttackEffectPlayback.Duration(2), 1e-5f);
        }

        [Test]
        public void Effect_FlippedRequest_NegatesScaleX()
        {
            var effectGo = new GameObject("Effect", typeof(SpriteRenderer));
            created.Add(effectGo);
            var effectView = effectGo.AddComponent<BattleAttackEffectView>();
            effectView.Play(new AttackEffectRequest(EffectArt(1), Vector3.zero, 0.5f, true), null);
            Assert.AreEqual(new Vector3(-0.5f, 0.5f, 1f), effectGo.transform.localScale);
        }

        [Test]
        public void Effect_Stop_DoesNotCallFinished()
        {
            var effectGo = new GameObject("Effect", typeof(SpriteRenderer));
            created.Add(effectGo);
            var effectView = effectGo.AddComponent<BattleAttackEffectView>();
            var called = false;
            effectView.Play(new AttackEffectRequest(EffectArt(1), Vector3.zero, 1f, false), _ => called = true);
            effectView.Stop();
            effectView.Advance(1f);
            Assert.IsFalse(called, "전투 정리(ClearAll)가 반환을 직접 한다 - 두 번 반환하지 않게");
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

        // 방향 전용 클립(Idle_Left 등)을 이름으로 더 끼운 컨트롤러(설계 129). 전투 이동인 Run은 항상 끼운다(설계 154).
        private AnimatorOverrideController MakeControllerWith(params string[] extraStates)
        {
            var aoc = MakeController(1f, extraStates.Contains(UnitAnimatorNames.AttackLeft), extraStates.Contains(UnitAnimatorNames.AttackRight));
            aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Run)] = Clip("Run", 0.5f);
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
        public void Run_TurnLeft_RightFacingBase_Flips()
        {
            var (unit, art) = BindWalker(new UnitArtFacings(UnitArtFacing.Front, UnitArtFacing.Front, UnitArtFacing.Front, UnitArtFacing.Right));
            WalkLeft(unit, 1);
            Assert.AreEqual(UnitAnimState.Run, AnimState);
            Assert.IsFalse(art.flipX, "0.05m - 아직 오른쪽");
            WalkLeft(unit, 1);
            Assert.IsTrue(art.flipX, "누적 0.1m - 왼쪽, 오른쪽 그림 기본 걷기 반전");
            Assert.AreEqual(UnitDirectionalClip.Base, PlayingClip);
        }

        [Test]
        public void Run_TurnLeft_DedicatedClip_SwitchesState()
        {
            var (unit, art) = BindWalker(default, UnitAnimatorNames.RunLeft);
            WalkLeft(unit, 2);
            Assert.AreEqual(UnitDirectionalClip.Left, PlayingClip, "Run_Left 전용 클립");
            Assert.IsFalse(art.flipX);
        }

        [Test]
        public void Run_AllFront_NeverFlips()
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
            var (unit, art) = BindWalker(new UnitArtFacings(UnitArtFacing.Right, UnitArtFacing.Right, UnitArtFacing.Front, UnitArtFacing.Right));
            unit.RaiseAttackStarted(TargetAt(2f));
            WalkLeft(unit, 3);
            Assert.IsFalse(art.flipX, "공격 도중 뒤집지 않는다");
            Tick(2f);
            Assert.IsTrue(art.flipX, "공격 끝 - 왼쪽 + 오른쪽 그림 = 반전");
        }

        // ===== 설계 154 - 전투 이동은 달리기, 달리기 그림이 없는 종류는 걷기로 대체 =====

        [Test]
        public void Moving_PlaysRunState()
        {
            var (_, animator) = AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeControllerWith(), Position = Vector2.zero };
            view.Bind(unit, null);
            WalkLeft(unit, 2);
            animator.Update(0f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(UnitAnimatorNames.Run));
        }

        // 설계 162 - 화면이 틱보다 잦으면 틱이 없는 프레임이 생긴다. 그 프레임에도 두 틱 사이를 그리고 이동으로 판정해야 한다.
        private void RunInterpolated(Action<float> eachFrame)
        {
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeControllerWith(), Position = Vector2.zero };
            var clock = new BattleTickClock();
            view.Bind(unit, null, clock);
            for (var i = 0; i < 40; i++)
            {
                clock.Run(BattleTickClock.TickSeconds / 4f, () => { unit.CapturePreviousPosition(); unit.Position += Vector2.right * 0.05f; return true; });
                eachFrame(Mathf.Lerp(unit.PreviousPosition.x, unit.Position.x, clock.Alpha));
            }
        }

        [Test]
        public void Interpolated_DrawsBetweenTicks()
        {
            AttachArt();
            var update = typeof(BattleCharacterUnitView).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            RunInterpolated(expectedX =>
            {
                update.Invoke(view, null);
                Assert.AreEqual(expectedX, go.transform.position.x, 1e-4f);
            });
        }

        [Test]
        public void Interpolated_MovementIsJudgedFromDrawnPosition()
        {
            AttachArt();
            var movement = (MovementStateTracker)typeof(BattleCharacterUnitView).GetField("movement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(view);
            var last = typeof(MovementStateTracker).GetField("lastPosition", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            RunInterpolated(expectedX =>
            {
                Tick(BattleTickClock.TickSeconds / 4f);
                Assert.AreEqual(expectedX, ((Vector2)last.GetValue(movement)).x, 1e-4f);
            });
            Assert.IsTrue(movement.IsMoving);
        }

        [Test]
        public void Moving_NoRunClip_FallsBackToWalk()
        {
            var (_, animator) = AttachArt();
            var aoc = MakeController(1f);
            aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Walk)] = Clip("Walk", 0.5f);
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = aoc, Position = Vector2.zero };
            view.Bind(unit, null);
            WalkLeft(unit, 2);
            animator.Update(0f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(UnitAnimatorNames.Walk), "달리기 없는 종류는 걷기 그림");
        }

        // ===== 설계 153 §6.2 - 파츠 프리팹이 있으면 그림 자식 아래 파츠 인스턴스로 표시(프레임 렌더러는 끔) =====

        private static readonly Color DeathTint = new(0.75f, 0.05f, 0.05f, 1f);

        // 루트 Animator + 파츠 렌더러 2개(하나는 공격 때만 켜지는 파츠처럼 꺼 둠).
        private GameObject MakeRig()
        {
            var rig = new GameObject("RigPrefab", typeof(Animator));
            created.Add(rig);
            foreach (var (name, on) in new[] { ("torso", true), ("side", false) })
            {
                var part = new GameObject(name, typeof(SpriteRenderer));
                part.transform.SetParent(rig.transform, false);
                part.GetComponent<SpriteRenderer>().enabled = on;
            }
            return rig;
        }

        private FakeUnit PartsUnit(GameObject rig, UnitArtFacings facings = default) =>
            new(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f), ArtRig = rig, ArtFacings = facings };

        private static GameObject PartsInstance(SpriteRenderer art) => art.transform.childCount > 0 ? art.transform.GetChild(0).gameObject : null;

        private static float FlashOf(SpriteRenderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetFloat("_Flash");
        }

        [Test]
        public void Parts_Bind_ShowsInstanceUnderArtNode_HidesFrame()
        {
            var (art, animator) = AttachArt();
            var rig = MakeRig();
            var unit = PartsUnit(rig);

            view.Bind(unit, null);

            var instance = PartsInstance(art);
            Assert.IsNotNull(instance, "그림 자식 아래에 붙여 1m 크기 맞춤을 물려받는다");
            Assert.IsTrue(instance.activeSelf);
            Assert.AreSame(unit.AnimatorController, instance.GetComponent<Animator>().runtimeAnimatorController);
            Assert.IsFalse(art.enabled, "프레임 렌더러는 끈다");
            Assert.IsFalse(animator.enabled);
            Assert.IsFalse(body.enabled);
        }

        [Test]
        public void Parts_Instance_UsesArtLayer()
        {
            var (art, _) = AttachArt();
            art.gameObject.layer = 5;
            view.Bind(PartsUnit(MakeRig()), null);

            foreach (var node in PartsInstance(art).GetComponentsInChildren<Transform>(true))
                Assert.AreEqual(5, node.gameObject.layer, node.name + ": 전투 카메라가 그리는 그림 레이어");
        }

        [Test]
        public void Parts_Flip_MirrorsInstanceRoot()
        {
            var (art, _) = AttachArt();
            view.Bind(PartsUnit(MakeRig(), new UnitArtFacings(UnitArtFacing.Left, UnitArtFacing.Left, UnitArtFacing.Left)), null);

            var instance = PartsInstance(art);
            Assert.Less(instance.transform.localScale.x, 0f, "오른쪽을 보는데 기본 그림이 왼쪽 - 반전");
            Assert.IsFalse(art.flipX, "프레임 렌더러는 건드리지 않는다");
            foreach (var part in instance.GetComponentsInChildren<SpriteRenderer>(true)) Assert.IsFalse(part.flipX);
        }

        [Test]
        public void Parts_DamageFlash_AppliesToAllParts()
        {
            var (art, _) = AttachArt();
            var unit = PartsUnit(MakeRig());
            view.Bind(unit, null);

            unit.RaiseDamaged();

            foreach (var part in PartsInstance(art).GetComponentsInChildren<SpriteRenderer>(true))
                Assert.AreEqual(1f, FlashOf(part), part.name + ": 꺼진 파츠도 같은 값(공격 중 켜질 수 있음)");
        }

        [Test]
        public void Parts_Died_TintsAllPartsAndFreezes()
        {
            var (art, _) = AttachArt();
            var unit = PartsUnit(MakeRig());
            view.Bind(unit, null);

            unit.RaiseDied();

            var instance = PartsInstance(art);
            foreach (var part in instance.GetComponentsInChildren<SpriteRenderer>(true)) Assert.AreEqual(DeathTint, part.color, part.name);
            Assert.AreEqual(0f, instance.GetComponent<Animator>().speed);
        }

        [Test]
        public void Parts_SortingOrder_OnSortingGroup([Values] bool byDepth)
        {
            BattleOptimization.DepthSorting = byDepth;
            var (art, _) = AttachArt();
            var unit = PartsUnit(MakeRig());
            unit.Position = new Vector2(0f, 2f);

            view.Bind(unit, null);

            Assert.AreEqual(byDepth ? 0 : -150, PartsInstance(art).GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder);
            Assert.AreEqual(byDepth ? BattleSortingOrder.At(1.5f, true).Z : 0f, PartsInstance(art).transform.position.z, 1e-6f);
        }

        [Test]
        public void Rebind_PartsThenFrames_HidesPartsInstance()
        {
            var (art, animator) = AttachArt();
            view.Bind(PartsUnit(MakeRig()), null);
            view.Unbind();

            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f) { AnimatorController = MakeController(1f) }, null);

            Assert.IsFalse(PartsInstance(art).activeSelf, "이전 유닛의 파츠가 남지 않는다");
            Assert.IsTrue(art.enabled);
            Assert.IsTrue(animator.enabled);
        }

        [Test]
        public void Rebind_SameRig_ReusesInstance()
        {
            var (art, _) = AttachArt();
            var rig = MakeRig();
            view.Bind(PartsUnit(rig), null);
            var first = PartsInstance(art);
            view.Unbind();
            Assert.IsFalse(first.activeSelf, "반환 시 파츠를 끈다");

            view.Bind(PartsUnit(rig), null);

            Assert.AreEqual(1, art.transform.childCount, "같은 프리팹이면 새로 만들지 않는다");
            Assert.IsTrue(first.activeSelf);
        }
    }
}
