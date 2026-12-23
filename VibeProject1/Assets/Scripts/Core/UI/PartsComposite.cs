using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Core
{
    /// <summary>
    /// 파츠를 불투명하게 한 장으로 합친 임시 텍스처. 파츠마다 투명도를 걸면 겹친 팔·턱·몸통이 비쳐 진한 얼룩이 되므로,
    /// 반투명할 때만 유닛 전체를 여기 합쳐 두고 투명도는 이 한 장에 한 번만 건다. 전투(페이드)와 정비창(도착 표시)이 같이 쓴다.
    /// 렌더러가 화면에 그려지지 않는 상태(forceRenderingOff)여도 합칠 수 있다. 텍스처는 반투명인 동안만 빌려 쓰므로 쓰는 쪽이 Release를 불러야 한다.
    /// </summary>
    internal sealed class PartsComposite
    {
        // 파츠 원본 밀도(1m당 500~553px)와 비슷하게 - 합치는 동안 그림이 흐려 보이지 않게.
        private const float PixelsPerMeter = 512f;
        private const int MaxTextureSize = 2048;
        // 가장자리 픽셀이 텍스처 끝에 닿아 번지지 않게 두는 여백(미터).
        private const float Margin = 0.02f;

        private static readonly int CompositeId = Shader.PropertyToID("_Composite");
        // 파츠 머티리얼별 합친 그림용 복제본 - 유닛마다 만들지 않는다.
        private static readonly Dictionary<Material, Material> displayMaterials = new();

        private readonly Transform root;
        private readonly SpriteRenderer[] renderers;
        private readonly int[] order;
        private readonly float[] depth;
        private CommandBuffer commands;
        private RenderTexture texture;

        public PartsComposite(Transform root, SpriteRenderer[] renderers)
        {
            this.root = root;
            this.renderers = renderers;
            order = new int[renderers.Length];
            depth = new float[renderers.Length];
        }

        /// <summary>합친 그림. 아직 합치지 않았거나 놓았으면 null.</summary>
        public Texture Texture => texture;

        /// <summary>합친 그림이 차지하는 자리(파츠 루트 기준, 미터). 루트의 반전·크기는 들어 있지 않다.</summary>
        public Rect Area { get; private set; }

        /// <summary>그대로 쓸 수 있는 그림이 있는지 - 그래픽 장치가 초기화되면 내용이 사라져 다시 합쳐야 한다.</summary>
        public bool IsReady => texture != null && texture.IsCreated();

        /// <summary>합친 그림을 그리는 머티리얼(미리 곱한 알파용).</summary>
        public Material DisplayMaterial => renderers.Length > 0 ? DisplayMaterialOf(renderers[0].sharedMaterial) : null;

        /// <summary>지금 자세 그대로 합친다. 그릴 파츠가 없으면 false.</summary>
        public bool Capture()
        {
            var toRoot = root.worldToLocalMatrix;
            if (!TryComputeArea(toRoot, out var area)) return false;
            Area = area;
            EnsureTexture(area);
            PartsDepthOrder.Sort(renderers, toRoot, depth, order);

            commands ??= new CommandBuffer { name = "PartsComposite" };
            commands.Clear();
            commands.SetRenderTarget(texture);
            commands.ClearRenderTarget(false, true, Color.clear);
            // 루트 공간을 그대로 찍는다 - 반전·크기는 합친 그림을 놓는 쪽이 한 번만 건다. 뷰 공간은 -z를 보므로 z만 뒤집는다.
            commands.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * toRoot,
                Matrix4x4.Ortho(area.xMin, area.xMax, area.yMin, area.yMax, -10f, 10f));
            foreach (var index in order)
                if (IsDrawn(renderers[index])) commands.DrawRenderer(renderers[index], renderers[index].sharedMaterial, 0, 0);
            Graphics.ExecuteCommandBuffer(commands);
            return true;
        }

        public void Release()
        {
            if (texture != null) RenderTexture.ReleaseTemporary(texture);
            texture = null;
            commands?.Release();
            commands = null;
        }

        private static bool IsDrawn(SpriteRenderer part) => part.enabled && part.sprite != null && part.gameObject.activeInHierarchy;

        private bool TryComputeArea(Matrix4x4 toRoot, out Rect area)
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            var any = false;
            foreach (var part in renderers)
            {
                if (!IsDrawn(part)) continue;
                any = true;
                var toArea = toRoot * part.transform.localToWorldMatrix;
                var bounds = part.sprite.bounds;
                for (var corner = 0; corner < 4; corner++)
                {
                    Vector2 point = toArea.MultiplyPoint3x4(new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x, (corner & 2) == 0 ? bounds.min.y : bounds.max.y, 0f));
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            }
            area = any ? Rect.MinMaxRect(min.x - Margin, min.y - Margin, max.x + Margin, max.y + Margin) : default;
            return any;
        }

        private void EnsureTexture(Rect area)
        {
            var width = Mathf.Clamp(Mathf.CeilToInt(area.width * PixelsPerMeter), 1, MaxTextureSize);
            var height = Mathf.Clamp(Mathf.CeilToInt(area.height * PixelsPerMeter), 1, MaxTextureSize);
            if (IsReady && texture.width == width && texture.height == height) return;
            if (texture != null) RenderTexture.ReleaseTemporary(texture);
            texture = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
        }

        private static Material DisplayMaterialOf(Material source)
        {
            if (source == null) return null;
            if (displayMaterials.TryGetValue(source, out var material) && material != null) return material;
            material = new Material(source) { name = source.name + " (Composite)", hideFlags = HideFlags.HideAndDontSave };
            material.SetFloat(CompositeId, 1f);
            displayMaterials[source] = material;
            return material;
        }
    }
}
