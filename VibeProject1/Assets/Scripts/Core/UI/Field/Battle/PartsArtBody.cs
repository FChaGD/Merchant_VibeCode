using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Core
{
    /// <summary>
    /// 파츠 방식 몸체(설계 153 §6.2) - 파츠 프리팹 인스턴스 하나. 루트의 Animator가 공용 컨트롤러(12상태)·파츠 Override를 재생하고,
    /// 파츠 간 앞뒤는 SortingGroup 안의 정렬 순서로(클립·프리팹에 깊이와 같은 순서로 기록 - SortingGroup은 z를 보지 않는다), 유닛 간 앞뒤는 SortingGroup 정렬 순서로 정한다.
    /// 반전은 인스턴스 루트의 x 크기 부호 - 클립은 루트 아래 노드만 움직여 루트 값을 덮지 않는다. 깜빡임·색은 모든 파츠에 같은 값을 건다.
    /// 투명도만은 파츠에 걸지 않는다 - 겹친 부위가 비쳐 보이므로 한 장으로 합친 그림(PartsComposite)에 한 번만 건다.
    /// </summary>
    internal sealed class PartsArtBody : IUnitArtBody
    {
        private static readonly int FlashPropertyId = Shader.PropertyToID("_Flash");
        private static readonly int ShadePropertyId = Shader.PropertyToID("_Shade");

        private readonly GameObject instance;
        private readonly Animator animator;
        private readonly SortingGroup sortingGroup;
        // 인스턴스를 만들 때 한 번 모은다 - 공격 중 켜고 끄는 파츠(궁수 옆모습)도 꺼진 채 포함해야 하므로 includeInactive.
        private readonly SpriteRenderer[] renderers;
        private readonly MaterialPropertyBlock flashBlock = new();
        private Color color = Color.white;

        private static readonly int AlphaPropertyId = Shader.PropertyToID("_Alpha");
        private static readonly int MainTexPropertyId = Shader.PropertyToID("_MainTex");
        private readonly PartsComposite composite;
        private readonly MaterialPropertyBlock compositeBlock = new();
        // 합친 그림을 놓는 사각형 - 처음 반투명해질 때 만들어 재사용한다.
        private MeshRenderer compositeRenderer;
        private Mesh compositeMesh;
        private bool compositeShown;
        private bool frozen;
        // 멈춘 자세를 합친 뒤 깜빡임·그늘 값이 바뀜 - 도주 직전 피격의 흰색이 합친 그림에 굳어 남지 않게 다시 합친다.
        private bool flashChanged;

        public PartsArtBody(GameObject instance)
        {
            this.instance = instance;
            animator = instance.GetComponent<Animator>();
            sortingGroup = instance.GetComponent<SortingGroup>();
            if (sortingGroup == null) sortingGroup = instance.AddComponent<SortingGroup>();
            renderers = instance.GetComponentsInChildren<SpriteRenderer>(true);
            composite = new PartsComposite(instance.transform, renderers);
        }

        public GameObject Instance => instance;

        public void Show(RuntimeAnimatorController controller)
        {
            instance.SetActive(true);
            animator.enabled = true;
            animator.runtimeAnimatorController = controller;
            animator.speed = 1f;
            frozen = false;
        }

        public void Hide()
        {
            HideComposite();
            if (animator != null) animator.enabled = false;
            instance.SetActive(false);
        }

        public void Play(int stateHash, float normalizedTime) => animator.Play(stateHash, 0, normalizedTime);
        public float NormalizedTime => animator.GetCurrentAnimatorStateInfo(0).normalizedTime;

        public void SetFlip(bool flip)
        {
            var scale = instance.transform.localScale;
            scale.x = flip ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x);
            instance.transform.localScale = scale;
        }

        public void SetFlash(float amount) => SetFloat(FlashPropertyId, amount);
        public void SetShade(float amount) => SetFloat(ShadePropertyId, amount);

        private void SetFloat(int propertyId, float amount)
        {
            flashChanged = true;
            foreach (var part in renderers)
            {
                part.GetPropertyBlock(flashBlock);
                flashBlock.SetFloat(propertyId, amount);
                part.SetPropertyBlock(flashBlock);
            }
        }

        // 클립은 색을 건드리지 않아 모든 파츠가 같은 색이다 - 마지막으로 건 값을 들고 있다가 돌려준다.
        public Color Color
        {
            get => color;
            set
            {
                var tintChanged = value.r != color.r || value.g != color.g || value.b != color.b;
                color = value;
                var opaque = new Color(value.r, value.g, value.b, 1f);
                foreach (var part in renderers) part.color = opaque;
                if (value.a >= 1f) HideComposite();
                else ShowComposite(value.a, tintChanged);
            }
        }

        // 자세가 멈춰 있으면(사망·도주) 한 번 합친 그림을 페이드 내내 쓰고, 움직이는 중이면 매번 다시 합친다.
        private void ShowComposite(float alpha, bool tintChanged)
        {
            var stale = !compositeShown || !frozen || tintChanged || flashChanged || !composite.IsReady;
            if (stale && !composite.Capture()) return;
            flashChanged = false;
            EnsureCompositeRenderer();
            if (stale) PlaceComposite(composite.Area);
            compositeBlock.SetTexture(MainTexPropertyId, composite.Texture);
            compositeBlock.SetFloat(AlphaPropertyId, alpha);
            compositeRenderer.SetPropertyBlock(compositeBlock);
            if (!compositeShown) SetCompositeShown(true);
        }

        private void HideComposite()
        {
            composite.Release();
            if (compositeShown) SetCompositeShown(false);
        }

        private void SetCompositeShown(bool shown)
        {
            compositeShown = shown;
            if (compositeRenderer != null) compositeRenderer.enabled = shown;
            // 켜짐(enabled)은 공격 클립이 쓰는 값이라 건드리지 않고 그리기만 막는다.
            foreach (var part in renderers)
                if (part != null) part.forceRenderingOff = shown;
        }

        private void EnsureCompositeRenderer()
        {
            if (compositeRenderer != null) return;
            var go = new GameObject("Composite", typeof(MeshFilter), typeof(MeshRenderer)) { layer = instance.layer };
            go.transform.SetParent(instance.transform, false);
            compositeMesh = new Mesh { name = "PartsComposite", hideFlags = HideFlags.HideAndDontSave };
            go.GetComponent<MeshFilter>().sharedMesh = compositeMesh;
            compositeRenderer = go.GetComponent<MeshRenderer>();
            compositeRenderer.sharedMaterial = composite.DisplayMaterial;
        }

        private void PlaceComposite(Rect area)
        {
            compositeMesh.Clear();
            compositeMesh.vertices = new Vector3[] { new(area.xMin, area.yMin), new(area.xMax, area.yMin), new(area.xMin, area.yMax), new(area.xMax, area.yMax) };
            compositeMesh.uv = new Vector2[] { new(0f, 0f), new(1f, 0f), new(0f, 1f), new(1f, 1f) };
            compositeMesh.colors32 = new Color32[] { new(255, 255, 255, 255), new(255, 255, 255, 255), new(255, 255, 255, 255), new(255, 255, 255, 255) };
            compositeMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        }

        public void Dispose()
        {
            composite.Release();
            if (compositeMesh == null) return;
            if (Application.isPlaying) Object.Destroy(compositeMesh);
            else Object.DestroyImmediate(compositeMesh);
        }

        public void SetSortingOrder(int order) => sortingGroup.sortingOrder = order;

        public void Freeze()
        {
            animator.speed = 0f;
            frozen = true;
        }
    }
}
