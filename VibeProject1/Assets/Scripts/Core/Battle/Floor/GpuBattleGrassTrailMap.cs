using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Game.Core
{
    /// <summary>
    /// 지나간 자국을 그래픽카드에서 갱신한다(Docs/설계/172번 §7). CPU 방식은 눌린 칸(200 대 200에서 약 8,700개)을 매 프레임 하나씩 계산해 메인 스레드를 가장 많이 썼다.
    /// 규칙은 CpuBattleGrassTrailMap과 같다. 매 프레임 "이번에 누르는 힘"을 그린 뒤 이전 상태와 합쳐 새 상태를 만든다.
    /// </summary>
    internal sealed class GpuBattleGrassTrailMap : IBattleGrassTrailMap
    {
        private const float CellSize = 0.25f;
        private const int PressPass = 0;
        private const int AdvancePass = 1;
        private const int VerticesPerPusher = 6;
        // 32비트 - 16비트는 고주사율에서 한 프레임의 복원량이 눈금보다 작아져 복원 시간이 달라진다.
        private const GraphicsFormat StateFormat = GraphicsFormat.R32G32B32A32_SFloat;

        private static readonly int StateId = Shader.PropertyToID("_State");
        private static readonly int TargetId = Shader.PropertyToID("_Target");
        private static readonly int PushersId = Shader.PropertyToID("_Pushers");
        private static readonly int FieldId = Shader.PropertyToID("_Field");
        private static readonly int RecoverSecondsId = Shader.PropertyToID("_RecoverSeconds");

        private readonly Material material;
        private readonly CommandBuffer commands = new() { name = "BattleGrassTrail" };
        private Vector3[] pusherData = new Vector3[64];
        private GraphicsBuffer pusherBuffer;
        // 머티리얼들이 잡고 있는 그림은 state 하나로 고정한다 - 두 장을 번갈아 쓰면 매 프레임 머티리얼에 다시 넣어야 한다.
        private RenderTexture state;
        private RenderTexture nextState;
        private RenderTexture target;
        private Vector2 min;
        private int size;
        private float reach;
        private float recoverSeconds;

        public Texture Texture => state;

        public GpuBattleGrassTrailMap(Shader shader) =>
            material = new Material(shader) { name = "BattleGrassTrail", hideFlags = HideFlags.HideAndDontSave };

        /// <summary>이 장치에서 쓸 수 있는지. 아니면 CPU 방식을 쓴다.</summary>
        public static bool IsSupported(Shader shader) => shader != null && shader.isSupported && SystemInfo.graphicsShaderLevel >= 45
            && SystemInfo.IsFormatSupported(StateFormat, GraphicsFormatUsage.Render) && SystemInfo.IsFormatSupported(StateFormat, GraphicsFormatUsage.Linear);

        public void Reset(Vector2 fieldMin, float fieldSize, float reach, float recoverSeconds)
        {
            min = fieldMin;
            this.reach = Mathf.Max(0.01f, reach);
            this.recoverSeconds = Mathf.Max(0.01f, recoverSeconds);
            var needed = Mathf.Max(1, Mathf.RoundToInt(fieldSize / CellSize));
            if (state == null || needed != size)
            {
                ReleaseTextures();
                size = needed;
                state = CreateTexture("BattleGrassTrail", GraphicsFormat.None);
                nextState = CreateTexture("BattleGrassTrailNext", GraphicsFormat.None);
                target = CreateTexture("BattleGrassTrailTarget", GraphicsFormat.D32_SFloat);
            }
            Clear();
        }

        public void Advance(IReadOnlyList<GrassPusher> pushers, float deltaTime)
        {
            if (state == null || deltaTime <= 0f) return;
            // 그래픽 장치가 초기화되면 내용이 사라진다 - 쓰레기 값 대신 자국 없는 상태에서 다시 시작한다.
            if (!state.IsCreated()) Clear();
            Upload(pushers);
            material.SetVector(FieldId, new Vector4(size * CellSize, CellSize, reach, deltaTime));
            material.SetFloat(RecoverSecondsId, recoverSeconds);
            material.SetTexture(StateId, state);
            material.SetTexture(TargetId, target);
            material.SetBuffer(PushersId, pusherBuffer);

            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.clear);
            if (pushers.Count > 0) commands.DrawProcedural(Matrix4x4.identity, material, PressPass, MeshTopology.Triangles, VerticesPerPusher, pushers.Count);
            commands.SetRenderTarget(nextState);
            commands.DrawProcedural(Matrix4x4.identity, material, AdvancePass, MeshTopology.Triangles, 3);
            commands.CopyTexture(nextState, state);
            Graphics.ExecuteCommandBuffer(commands);
        }

        public void Dispose()
        {
            ReleaseTextures();
            pusherBuffer?.Release();
            pusherBuffer = null;
            commands.Release();
            Destroy(material);
        }

        private void Upload(IReadOnlyList<GrassPusher> pushers)
        {
            if (pusherData.Length < pushers.Count) pusherData = new Vector3[Mathf.NextPowerOfTwo(pushers.Count)];
            for (var i = 0; i < pushers.Count; i++)
            {
                var position = pushers[i].Position - min;
                pusherData[i] = new Vector3(position.x, position.y, pushers[i].BodyRadius);
            }
            if (pusherBuffer == null || pusherBuffer.count < pusherData.Length)
            {
                pusherBuffer?.Release();
                pusherBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, pusherData.Length, sizeof(float) * 3);
            }
            pusherBuffer.SetData(pusherData, 0, 0, pushers.Count);
        }

        private void Clear()
        {
            commands.Clear();
            commands.SetRenderTarget(state);
            commands.ClearRenderTarget(false, true, Color.clear);
            Graphics.ExecuteCommandBuffer(commands);
        }

        private RenderTexture CreateTexture(string name, GraphicsFormat depth)
        {
            var texture = new RenderTexture(new RenderTextureDescriptor(size, size, StateFormat, depth))
            {
                name = name, hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            texture.Create();
            return texture;
        }

        private void ReleaseTextures()
        {
            foreach (var texture in new[] { state, nextState, target })
            {
                if (texture == null) continue;
                texture.Release();
                Destroy(texture);
            }
            state = nextState = target = null;
        }

        private static void Destroy(Object target)
        {
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }
    }
}
