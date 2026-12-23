using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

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

        [Test]
        public void Play_Walk_NoWalkClip_FallsBackToRun()
        {
            var controller = UnitArtTestFixtures.MakeController(created);
            controller[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Walk)] = null;
            var run = new AnimationClip { name = "Run" };
            created.Add(run);
            controller[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Run)] = run;
            view.Play(controller, default, UnitAnimState.Walk, UnitFacingSide.Right);
            animator.Update(0f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(UnitAnimatorNames.Run), "걷기 없는 종류는 달리기 그림(설계 154)");
        }

        // ===== 설계 153 §6.3 - 파츠 방식: 숨긴 파츠 인스턴스 → 파츠별 UI Image 복사 =====

        // 루트 Animator + 그림 있는 파츠 2개(하나는 꺼짐) - 깊이(z)는 torso가 뒤(0.02), arm이 앞(-0.01).
        private GameObject MakeRig()
        {
            var rig = new GameObject("RigPrefab", typeof(Animator));
            created.Add(rig);
            var texture = new Texture2D(4, 4);
            created.Add(texture);
            foreach (var (name, on, z) in new[] { ("torso", true, 0.02f), ("arm", false, -0.01f) })
            {
                var part = new GameObject(name, typeof(SpriteRenderer));
                part.transform.SetParent(rig.transform, false);
                part.transform.localPosition = new Vector3(0.1f, 0.2f, z);
                var renderer = part.GetComponent<SpriteRenderer>();
                var sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
                sprite.name = name;
                created.Add(sprite);
                renderer.sprite = sprite;
                renderer.enabled = on;
            }
            return rig;
        }

        private static void LateUpdate(UnitArtImageView target) =>
            typeof(UnitArtImageView).GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);

        private Image[] PartImages()
        {
            var root = view.transform.Find("Parts");
            Assert.IsNotNull(root, "파츠 Image 묶음");
            return root.GetComponentsInChildren<Image>(true);
        }

        [Test]
        public void PartsView_ProxyRenderersHidden()
        {
            view.Play(UnitArtTestFixtures.MakeController(created), default, UnitAnimState.Idle, UnitFacingSide.Right, MakeRig());

            var proxies = view.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (var part in proxies)
                if (part.name != "Proxy") Assert.IsTrue(part.forceRenderingOff, part.name + ": 숨긴 재생용 - 월드에 그리지 않는다");
            Assert.IsFalse(animator.enabled, "프레임 숨긴 Animator는 끈다");
        }

        [Test]
        public void PartsView_CopiesEnabledSpriteAndDepthOrder()
        {
            ((RectTransform)view.transform).sizeDelta = new Vector2(100f, 100f);
            view.Play(UnitArtTestFixtures.MakeController(created), default, UnitAnimState.Idle, UnitFacingSide.Right, MakeRig());

            LateUpdate(view);

            var images = PartImages();
            Assert.AreEqual(2, images.Length);
            var torso = System.Array.Find(images, i => i.sprite != null && i.sprite.name == "torso");
            Assert.IsNotNull(torso, "켜진 파츠의 그림을 복사");
            Assert.IsTrue(torso.enabled);
            Assert.AreEqual(new Vector2(10f, 20f), torso.rectTransform.anchoredPosition, "0.1m·0.2m × 상자 100px");
            Assert.AreEqual(new Vector2(4f, 4f), torso.rectTransform.sizeDelta, "4px ÷ 100px/m × 100px/m");
            Assert.IsFalse(System.Array.Exists(images, i => i.enabled && i != torso), "꺼진 파츠는 그리지 않는다");
            Assert.AreEqual(0, torso.transform.GetSiblingIndex(), "깊이가 큰(뒤) 파츠가 먼저");
            Assert.IsFalse(torso.raycastTarget, "입력은 아래 아이콘이 받는다");
        }

        [Test]
        public void PartsView_SwitchToFrames_HidesPartImages()
        {
            var controller = UnitArtTestFixtures.MakeController(created);
            view.Play(controller, default, UnitAnimState.Idle, UnitFacingSide.Right, MakeRig());
            LateUpdate(view);

            view.Play(controller, default, UnitAnimState.Idle, UnitFacingSide.Right);
            LateUpdate(view);

            foreach (var image in PartImages()) Assert.IsFalse(image.enabled, "프레임으로 바뀌면 파츠 Image를 끈다");
            Assert.IsTrue(animator.enabled);
        }

        [Test]
        public void PartsView_SetAlpha_ShowsOneCompositeInsteadOfPartImages()
        {
            ((RectTransform)view.transform).sizeDelta = new Vector2(100f, 100f);
            view.ShowFirstFrame(UnitArtTestFixtures.MakeController(created), default, MakeRig());

            view.SetAlpha(0.5f);

            foreach (var image in PartImages()) Assert.IsFalse(image.enabled, "파츠마다 투명도를 걸면 겹친 부위가 비친다");
            var composite = view.GetComponentInChildren<RawImage>(true);
            Assert.IsTrue(composite.enabled);
            Assert.IsNotNull(composite.texture);
            Assert.AreEqual(0.5f, composite.color.a);
            Assert.IsFalse(composite.raycastTarget);
            Assert.AreEqual(10f, composite.rectTransform.anchoredPosition.x, 0.01f, "켜진 파츠(0.1m, 0.2m)의 자리 × 상자 100px");
            Assert.AreEqual(20f, composite.rectTransform.anchoredPosition.y, 0.01f);

            view.SetAlpha(1f);

            Assert.IsFalse(composite.enabled, "불투명으로 돌아오면 파츠 Image로 그린다");
            Assert.IsTrue(System.Array.Exists(PartImages(), i => i.enabled));
        }

        [Test]
        public void PartsView_Clear_ReleasesComposite()
        {
            view.ShowFirstFrame(UnitArtTestFixtures.MakeController(created), default, MakeRig());
            view.SetAlpha(0.5f);

            view.Clear();

            var composite = view.GetComponentInChildren<RawImage>(true);
            Assert.IsFalse(composite.enabled);
            Assert.IsNull(composite.texture, "빌린 텍스처를 놓은 뒤 가리키지 않는다");
        }
    }
}
