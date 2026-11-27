using System;
using System.Collections.Generic;
using NUnit.Framework;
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
            public UnitSpriteAnimationSet AnimationSet { get; set; }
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
        public void TearDown() => UnityEngine.Object.DestroyImmediate(go);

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

        // 설계 123 §5.4 - 그림 세트가 있으면 그림 전용 자식 렌더러로 표시하고, 풀 재사용 시 그림 없는 유닛은 기존 도형으로 돌아와야 한다.
        private SpriteRenderer AttachArt()
        {
            var art = new GameObject("ArtBody", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            art.transform.SetParent(go.transform, false);
            typeof(BattleCharacterUnitView).GetField("artRenderer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(view, art);
            return art;
        }

        private static UnitSpriteAnimationSet MakeSet()
        {
            var set = ScriptableObject.CreateInstance<UnitSpriteAnimationSet>();
            set.SetClips(new List<UnitSpriteClip>
            {
                new UnitSpriteClip(UnitSpriteClipNames.Idle, new Sprite[2], new[] { 0.1f, 0.1f }, loop: true),
                new UnitSpriteClip(UnitSpriteClipNames.Walk, new Sprite[2], new[] { 0.1f, 0.1f }, loop: true),
            });
            return set;
        }

        [Test]
        public void Bind_WithAnimationSet_EnablesArtAndDisablesRoot()
        {
            var art = AttachArt();
            var set = MakeSet();
            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f) { AnimationSet = set }, null);

            Assert.IsFalse(body.enabled);
            Assert.IsTrue(art.enabled);
            Assert.AreEqual(Color.white, art.color, "진영 색을 곱하지 않는다(기획 122 5-1)");
            Assert.AreEqual(1f, art.transform.lossyScale.y, 1e-4f, "그림 높이 1m");
            UnityEngine.Object.DestroyImmediate(set);
        }

        [Test]
        public void Rebind_WithoutSet_RestoresRoot()
        {
            var art = AttachArt();
            var set = MakeSet();
            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f) { AnimationSet = set }, null);
            view.Unbind();
            Assert.IsFalse(art.enabled, "반환 시 그림을 끈다");

            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f), null);
            Assert.IsTrue(body.enabled);
            Assert.IsFalse(art.enabled);
            Assert.AreEqual(new Color(0.3f, 0.5f, 1f, 1f), body.color);
            UnityEngine.Object.DestroyImmediate(set);
        }

        [Test]
        public void Bind_WithSet_ButNoArtRenderer_FallsBackToRoot()
        {
            var set = MakeSet();
            view.Bind(new FakeUnit(isAlly: true, maxHp: 100f) { AnimationSet = set }, null);

            Assert.IsTrue(body.enabled, "그림 렌더러가 없는 옛 프리팹이면 기존 표시");
            UnityEngine.Object.DestroyImmediate(set);
        }

        // ===== 설계 124 §5.3·125 §5.2 - 공격 재생·복귀·취소 (검진 #3) =====

        private readonly List<UnityEngine.Object> created = new();

        private Sprite MakeSprite(string name)
        {
            var tex = new Texture2D(2, 2);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
            sprite.name = name;
            created.Add(tex);
            created.Add(sprite);
            return sprite;
        }

        // 대기·이동은 한 장짜리(0.5초)라 경과 시간과 무관하게 같은 그림 - 공격 시간 0이면 첫 갱신에서 바로 끝난다.
        private UnitSpriteAnimationSet MakeAttackSet(float attackSeconds, out Sprite idle, out Sprite attack)
        {
            idle = MakeSprite("Idle");
            attack = MakeSprite("Attack");
            var set = ScriptableObject.CreateInstance<UnitSpriteAnimationSet>();
            created.Add(set);
            set.SetClips(new List<UnitSpriteClip>
            {
                new(UnitSpriteClipNames.Idle, new[] { idle }, new[] { 0.5f }, loop: true),
                new(UnitSpriteClipNames.Walk, new[] { MakeSprite("Walk") }, new[] { 0.5f }, loop: true),
                new(UnitSpriteClipNames.Attack, new[] { attack }, new[] { attackSeconds }, loop: false, new[] { 0 }),
            });
            return set;
        }

        private void TickAnimation() =>
            typeof(BattleCharacterUnitView).GetMethod("TickAnimation", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(view, null);

        [TearDown]
        public void DestroyCreated()
        {
            foreach (var o in created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void AttackStarted_PlaysAttackClip()
        {
            var art = AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimationSet = MakeAttackSet(1f, out var idle, out var attack) };
            view.Bind(unit, null);
            Assert.AreEqual(idle, art.sprite);

            unit.RaiseAttackStarted();
            Assert.AreEqual(attack, art.sprite);
        }

        [Test]
        public void AttackFinished_ReturnsToIdle()
        {
            var art = AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimationSet = MakeAttackSet(0f, out var idle, out _) };
            view.Bind(unit, null);

            unit.RaiseAttackStarted();
            TickAnimation();
            Assert.AreEqual(idle, art.sprite, "한 번 재생 클립이 끝나면 대기로 돌아간다");
        }

        [Test]
        public void AttackCanceled_ReturnsToIdle()
        {
            var art = AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimationSet = MakeAttackSet(1f, out var idle, out _) };
            view.Bind(unit, null);

            unit.RaiseAttackStarted();
            unit.RaiseAttackCanceled();
            Assert.AreEqual(idle, art.sprite);
            TickAnimation();
            Assert.AreEqual(idle, art.sprite, "취소 후 공격 그림으로 되돌아가지 않는다");
        }

        [Test]
        public void SetWithoutAttack_IgnoresAttackStarted()
        {
            var art = AttachArt();
            var set = MakeSet();
            created.Add(set);
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimationSet = set };
            view.Bind(unit, null);
            var before = art.sprite;

            unit.RaiseAttackStarted();
            Assert.AreEqual(before, art.sprite);
        }

        [Test]
        public void Unbind_UnsubscribesAttackEvents_AndRebindStartsIdle()
        {
            var art = AttachArt();
            var unit = new FakeUnit(isAlly: true, maxHp: 100f) { AnimationSet = MakeAttackSet(1f, out var idle, out var attack) };
            view.Bind(unit, null);
            Assert.AreEqual(2, unit.AttackSubscribers);
            unit.RaiseAttackStarted();

            view.Unbind();
            Assert.AreEqual(0, unit.AttackSubscribers);

            var next = new FakeUnit(isAlly: true, maxHp: 100f) { AnimationSet = unit.AnimationSet };
            view.Bind(next, null);
            Assert.AreEqual(idle, art.sprite, "공격 재생 중 반환돼도 다음 바인딩은 대기부터");
            TickAnimation();
            Assert.AreEqual(idle, art.sprite);
        }
    }
}
