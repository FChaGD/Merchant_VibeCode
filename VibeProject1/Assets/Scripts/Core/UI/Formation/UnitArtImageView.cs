using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 정비창(UGUI)에서 유닛 애니메이션을 재생한다(설계 129 §5.4, 접근안 A). 내보낸 클립은 SpriteRenderer의 그림을 바꾸도록 만들어져 Image에는
    /// 직접 걸 수 없어서, 숨긴 자식의 SpriteRenderer(꺼짐)+Animator가 전투와 같은 Override를 재생하고 그 그림을 프레임 끝에 Image로 복사한다 -
    /// 정본(Unity 클립)·방향 규칙을 전투와 공유하기 위해서다. Animator는 렌더러가 꺼져 있어도 돌도록 AlwaysAnimate.
    /// 파츠 방식(설계 153 §6.3)도 같은 구조다 - 숨긴 파츠 인스턴스(렌더러 forceRenderingOff)를 재생하고 파츠마다 위치·각도·크기·그림·켜짐을
    /// 같은 수의 UI Image에 복사한다. 앞뒤 순서는 파츠 깊이(z)로 자식 순서를 맞춘다.
    /// 반투명 표시(도착 표시)는 파츠 Image 대신 한 장으로 합친 그림(PartsComposite)을 쓴다 - Image마다 투명도를 걸면 겹친 부위가 비친다.
    /// 그림 Image는 입력을 받지 않는다(아래 아이콘·원이 클릭·드래그를 받는다). 크기·위치는 규격 통일된 그림의 기준점·밀도로 정한다.
    /// </summary>
    public class UnitArtImageView : MonoBehaviour
    {
        // 그림 1m(몸 높이)를 이 오브젝트 높이의 몇 배로 그릴지 - 이 오브젝트는 칸 아이콘(칸의 80%)·이동 아이콘(칸의 60%) 크기를 따라간다.
        private const float MetersToBoxHeight = 1f;

        [SerializeField] private Image artImage;
        [SerializeField] private SpriteRenderer proxyRenderer;
        [SerializeField] private Animator proxyAnimator;

        private RuntimeAnimatorController controller;
        private UnitArtFacings facings;
        private static readonly int StateCount = System.Enum.GetValues(typeof(UnitAnimState)).Length;
        private readonly bool[] hasLeftClip = new bool[StateCount];
        private readonly bool[] hasRightClip = new bool[StateCount];
        // 걷기·달리기 기본 클립 유무 - 한쪽만 있는 종류는 다른 쪽으로 대체한다(설계 154).
        private bool hasWalkClip, hasRunClip;
        private UnitAnimState state;
        private UnitFacingSide side = UnitFacingSide.Right;
        private UnitDirectionalClip playingClip;
        private Sprite shownSprite;
        private float laidOutBoxHeight;
        private bool still;
        private bool animatorReset;
        private float alpha = 1f;

        // 파츠 방식 상태 - rig가 null이면 프레임 방식.
        private GameObject rig;
        private PartsProxy parts;
        // 프리팹별 숨긴 인스턴스 - 아이콘 풀이 다른 종류 유닛으로 재사용돼도 만들고 지우지 않는다.
        private readonly Dictionary<GameObject, PartsProxy> partsProxies = new();
        private RectTransform partsRoot;
        private readonly List<Image> partImages = new();
        private int[] partOrder = System.Array.Empty<int>();
        private int[] sortedOrder = System.Array.Empty<int>();
        private float[] partDepth = System.Array.Empty<float>();
        // 반투명일 때 파츠 Image 대신 켜는 합친 그림.
        private RawImage compositeImage;

        private sealed class PartsProxy
        {
            public GameObject Instance;
            public Animator Animator;
            public SpriteRenderer[] Renderers;
            public PartsComposite Composite;
        }

        public bool IsShowing => controller != null;

        private Animator ActiveAnimator => parts != null ? parts.Animator : proxyAnimator;

        /// <summary>대기·걷기(·달리기)를 재생한다. 같은 상태·방향이면 다시 시작하지 않는다(매 프레임 불려도 된다). rig = 파츠 프리팹(파츠 방식), null이면 프레임.</summary>
        public void Play(RuntimeAnimatorController newController, UnitArtFacings newFacings, UnitAnimState newState, UnitFacingSide newSide, GameObject newRig = null)
        {
            var rebound = Bind(newController, newFacings, newRig);
            if (controller == null) return;
            newState = UnitMovementClipRule.Resolve(newState, hasWalkClip, hasRunClip);
            var wasStill = still;
            still = false;
            ActiveAnimator.enabled = true;
            ActiveAnimator.speed = 1f;
            if (rebound || wasStill || animatorReset || newState != state)
            {
                animatorReset = false;
                state = newState;
                side = newSide;
                PlayFrom(0f);
                return;
            }
            SetSide(newSide);
        }

        /// <summary>대기 첫 프레임 정지(드래그 고스트, 설계 129 §3) - 한 번 평가해 그림을 복사한 뒤 Animator를 끈다.</summary>
        public void ShowFirstFrame(RuntimeAnimatorController newController, UnitArtFacings newFacings, GameObject newRig = null)
        {
            // 도착 표시는 매 프레임 다시 그려진다 - 같은 유닛의 정지 그림이면 Animator를 다시 평가하지 않는다.
            if (still && newController != null && newController == controller && newRig == rig) return;
            Bind(newController, newFacings, newRig);
            if (controller == null) return;
            still = true;
            state = UnitAnimState.Idle;
            side = UnitFacingSide.Right;
            var animator = ActiveAnimator;
            animator.enabled = true;
            PlayFrom(0f);
            animator.Update(0f);
            CopyArt();
            animator.enabled = false;
        }

        /// <summary>걷는 중 방향만 바뀌면 같은 칸이면 반전만, 다른 칸이면 진행 위치를 유지해 이어 재생(걸음 박자 유지, 전투 뷰와 같은 규칙).</summary>
        public void SetSide(UnitFacingSide newSide)
        {
            if (controller == null || still || newSide == side) return;
            side = newSide;
            var (clip, flip) = Choose();
            SetFlip(flip);
            if (clip == playingClip) return;
            PlayFrom(ActiveAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f);
        }

        /// <summary>그림 불투명도(도착 표시 0.5, 설계 129 후속). 반투명 표시는 그림 Image에만 곱한다 - 아이콘·글자에는 영향 없음.</summary>
        public void SetAlpha(float newAlpha)
        {
            if (Mathf.Approximately(alpha, newAlpha)) return; // 도착 표시는 매 프레임 부른다
            alpha = newAlpha;
            if (artImage != null) ApplyAlpha(artImage);
            if (parts != null) CopyParts(((RectTransform)transform).rect.height);
        }

        public void Clear()
        {
            controller = null;
            shownSprite = null;
            still = false;
            if (proxyAnimator != null)
            {
                proxyAnimator.runtimeAnimatorController = null;
                proxyAnimator.enabled = false;
            }
            if (artImage != null)
            {
                artImage.sprite = null;
                artImage.enabled = false;
            }
            UseParts(null);
            rig = null;
        }

        // 컨트롤러·파츠 프리팹이 바뀌었을 때만 방향 칸 유무를 다시 조회한다 - 아이콘 풀이 다른 유닛에 재사용될 때.
        private bool Bind(RuntimeAnimatorController newController, UnitArtFacings newFacings, GameObject newRig)
        {
            if (newController == null || artImage == null || proxyAnimator == null || proxyRenderer == null)
            {
                Clear();
                return false;
            }
            facings = newFacings;
            if (newController == controller && newRig == rig) return false;
            controller = newController;
            rig = newRig;
            foreach (UnitAnimState s in System.Enum.GetValues(typeof(UnitAnimState)))
            {
                hasLeftClip[(int)s] = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.StateOf(s, UnitDirectionalClip.Left));
                hasRightClip[(int)s] = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.StateOf(s, UnitDirectionalClip.Right));
            }
            hasWalkClip = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.Walk);
            hasRunClip = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.Run);
            proxyRenderer.enabled = false;
            shownSprite = null;
            if (rig != null)
            {
                proxyAnimator.runtimeAnimatorController = null;
                proxyAnimator.enabled = false;
                artImage.sprite = null;
                artImage.enabled = false;
                UseParts(ProxyOf(rig));
                parts.Animator.runtimeAnimatorController = controller;
            }
            else
            {
                UseParts(null);
                proxyAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                proxyAnimator.runtimeAnimatorController = controller;
                artImage.enabled = true;
            }
            return true;
        }

        private void PlayFrom(float normalizedTime)
        {
            var (clip, flip) = Choose();
            playingClip = clip;
            SetFlip(flip);
            ActiveAnimator.Play(UnitAnimatorNames.HashOf(state, clip), 0, normalizedTime);
        }

        private (UnitDirectionalClip clip, bool flip) Choose() =>
            UnitDirectionalClipRule.Choose(side, facings.For(state), hasLeftClip[(int)state], hasRightClip[(int)state]);

        private void SetFlip(bool flip)
        {
            var target = parts != null ? partsRoot : artImage.rectTransform;
            var scale = target.localScale;
            scale.x = flip ? -1f : 1f;
            target.localScale = scale;
        }

        // 숨겨지면(이동 아이콘·칸 아이콘 풀 반환, 패널 닫힘) Animator가 기본 상태(대기)로 돌아간다. 기억한 상태는 그대로라 다시 보일 때
        // 같은 상태 Play를 무시해 걷기 대신 대기가 재생됐다(2026-11-30 Field 재배치 두 번째 이동부터) - 다음 Play가 반드시 다시 걸게 한다.
        private void OnDisable()
        {
            animatorReset = true;
            parts?.Composite.Release(); // 다시 보이면 LateUpdate가 새로 합친다
        }

        private void OnDestroy()
        {
            foreach (var proxy in partsProxies.Values) proxy.Composite.Release();
        }

        private void LateUpdate()
        {
            if (controller == null) return;
            if (!still)
            {
                CopyArt();
                return;
            }
            // 정지 그림은 Animator가 꺼져 그림이 그대로지만, 상자가 커지거나 줄면(배틀 테스트 고스트 줌) 다시 배치한다.
            var boxHeight = ((RectTransform)transform).rect.height;
            var compositeLost = parts != null && alpha < 1f && !parts.Composite.IsReady;
            if (!compositeLost && Mathf.Approximately(boxHeight, laidOutBoxHeight)) return;
            if (parts != null) CopyParts(boxHeight);
            else if (shownSprite != null) Layout(shownSprite, boxHeight);
        }

        private void CopyArt()
        {
            var boxHeight = ((RectTransform)transform).rect.height;
            if (parts != null)
            {
                CopyParts(boxHeight);
                return;
            }
            var sprite = proxyRenderer.sprite;
            if (sprite == shownSprite && Mathf.Approximately(boxHeight, laidOutBoxHeight)) return;
            shownSprite = sprite;
            artImage.sprite = sprite;
            artImage.enabled = sprite != null;
            if (sprite != null) Layout(sprite, boxHeight);
        }

        // 규격 통일(설계 129 §5.5)로 종류 안 모든 프레임의 크기·밀도·기준점이 같아 동작이 바뀌어도 위치가 튀지 않는다.
        // 그림 기준점(몸 가운데)을 상자 중심에 둔다.
        private void Layout(Sprite sprite, float boxHeight)
        {
            laidOutBoxHeight = boxHeight;
            var rect = artImage.rectTransform;
            var pixelsPerMeter = boxHeight * MetersToBoxHeight;
            var sizeMeters = sprite.rect.size / sprite.pixelsPerUnit;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            rect.sizeDelta = sizeMeters * pixelsPerMeter;
            rect.anchoredPosition = Vector2.zero;
        }

        // 파츠마다 리그 기준 변환을 상자 좌표로 옮긴다. 파츠 수가 20~29개라 매 프레임 복사해도 작다(설계 153 §9).
        private void CopyParts(float boxHeight)
        {
            laidOutBoxHeight = boxHeight;
            var pixelsPerMeter = boxHeight * MetersToBoxHeight;
            if (alpha < 1f)
            {
                ShowComposite(pixelsPerMeter);
                return;
            }
            HideComposite();
            var rigRoot = parts.Instance.transform;
            var toRig = rigRoot.worldToLocalMatrix;
            var renderers = parts.Renderers;
            for (var i = 0; i < renderers.Length; i++)
            {
                var part = renderers[i];
                var image = partImages[i];
                var sprite = part.sprite;
                var on = part.enabled && part.gameObject.activeInHierarchy && sprite != null;
                image.enabled = on;
                if (!on) continue;
                image.sprite = sprite;
                var (position, rotation, scale) = UnitPartsLayoutMath.ToBox(toRig * part.transform.localToWorldMatrix, pixelsPerMeter);
                var rect = image.rectTransform;
                rect.pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
                rect.sizeDelta = sprite.rect.size / sprite.pixelsPerUnit * pixelsPerMeter;
                rect.anchoredPosition = position;
                rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
                rect.localScale = new Vector3(scale.x, scale.y, 1f);
            }
            SortParts(toRig);
        }

        // 파츠를 한 장으로 합쳐 투명도를 한 번만 건다. 파츠 Image는 끈다.
        private void ShowComposite(float pixelsPerMeter)
        {
            foreach (var image in partImages) image.enabled = false;
            var composite = parts.Composite;
            EnsureCompositeImage();
            compositeImage.enabled = composite.Capture();
            if (!compositeImage.enabled) return;
            compositeImage.texture = composite.Texture;
            compositeImage.material = composite.DisplayMaterial;
            compositeImage.color = new Color(1f, 1f, 1f, alpha);
            var rect = compositeImage.rectTransform;
            rect.sizeDelta = composite.Area.size * pixelsPerMeter;
            rect.anchoredPosition = composite.Area.center * pixelsPerMeter;
        }

        private void HideComposite()
        {
            parts?.Composite.Release();
            if (compositeImage == null) return;
            compositeImage.enabled = false;
            compositeImage.texture = null;
        }

        private void EnsureCompositeImage()
        {
            if (compositeImage != null) return;
            var go = new GameObject("Composite", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(partsRoot, false);
            compositeImage = go.GetComponent<RawImage>();
            compositeImage.raycastTarget = false;
            var rect = compositeImage.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        }

        // 깊이(z)가 클수록 뒤 - 리그 공간 z 내림차순으로 자식 순서를 맞춘다(전투의 파츠 정렬 순서와 같은 순서). 순서가 바뀐 프레임에만 다시 놓는다.
        private void SortParts(Matrix4x4 toRig)
        {
            var renderers = parts.Renderers;
            var count = renderers.Length;
            if (partOrder.Length != count)
            {
                partOrder = new int[count];
                sortedOrder = new int[count];
                partDepth = new float[count];
                for (var i = 0; i < count; i++) partOrder[i] = -1;
            }
            PartsDepthOrder.Sort(renderers, toRig, partDepth, sortedOrder);
            var changed = false;
            for (var i = 0; i < count; i++)
            {
                if (sortedOrder[i] == partOrder[i]) continue;
                partOrder[i] = sortedOrder[i];
                changed = true;
            }
            if (!changed) return;
            for (var i = 0; i < count; i++) partImages[partOrder[i]].transform.SetSiblingIndex(i);
        }

        private PartsProxy ProxyOf(GameObject prefab)
        {
            if (partsProxies.TryGetValue(prefab, out var proxy)) return proxy;
            var instance = Instantiate(prefab, proxyRenderer.transform, false);
            instance.name = prefab.name;
            proxy = new PartsProxy
            {
                Instance = instance,
                Animator = instance.GetComponent<Animator>(),
                Renderers = instance.GetComponentsInChildren<SpriteRenderer>(true),
            };
            // 숨긴 재생용 - 클립이 켜짐(m_Enabled)을 바꿔도 그려지지 않게 렌더러 자체 표시를 막는다.
            foreach (var part in proxy.Renderers) part.forceRenderingOff = true;
            proxy.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            proxy.Composite = new PartsComposite(instance.transform, proxy.Renderers);
            partsProxies[prefab] = proxy;
            return proxy;
        }

        // 쓸 숨긴 인스턴스를 고르고 나머지는 끈다. 파츠 Image는 파츠 수만큼 재사용(부족하면 추가, 남으면 끔).
        private void UseParts(PartsProxy proxy)
        {
            foreach (var other in partsProxies.Values)
            {
                if (other == proxy) continue;
                other.Composite.Release();
                if (other.Animator != null) other.Animator.enabled = false;
                other.Instance.SetActive(false);
            }
            HideComposite();
            parts = proxy;
            if (proxy == null)
            {
                foreach (var image in partImages) image.enabled = false;
                return;
            }
            proxy.Instance.SetActive(true);
            EnsurePartsRoot();
            while (partImages.Count < proxy.Renderers.Length)
            {
                var go = new GameObject("Part", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(partsRoot, false);
                var image = go.GetComponent<Image>();
                image.raycastTarget = false;
                var rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                partImages.Add(image);
            }
            for (var i = proxy.Renderers.Length; i < partImages.Count; i++) partImages[i].enabled = false;
            partOrder = System.Array.Empty<int>();
        }

        // 그림 Image와 같은 부모·같은 자리(상자 중심)에 둔다 - 그림 Image 바로 뒤 형제라 아이콘·글자와의 앞뒤는 그림 Image와 같다.
        private void EnsurePartsRoot()
        {
            if (partsRoot != null) return;
            var go = new GameObject("Parts", typeof(RectTransform));
            partsRoot = (RectTransform)go.transform;
            partsRoot.SetParent(artImage.transform.parent, false);
            partsRoot.SetSiblingIndex(artImage.transform.GetSiblingIndex() + 1);
            partsRoot.anchorMin = partsRoot.anchorMax = new Vector2(0.5f, 0.5f);
            partsRoot.sizeDelta = Vector2.zero;
            partsRoot.anchoredPosition = Vector2.zero;
        }

        private void ApplyAlpha(Image image)
        {
            var color = image.color;
            color.a = alpha;
            image.color = color;
        }
    }
}
