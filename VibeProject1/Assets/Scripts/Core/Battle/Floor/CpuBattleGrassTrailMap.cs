using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Game.Core
{
    /// <summary>
    /// 자국 지도의 CPU 구현(Docs/설계/168번 §5.3). 값이 남은 칸만 목록으로 들고 갱신한다 - 전체 칸은 최대 약 13만 개라 매 프레임 훑지 않는다.
    /// 텍스처는 부호 있는 8비트 4채널이다(A는 쓰지 않는다 - 3채널 형식은 지원하지 않는 기기가 많다) - 0이 정확히 표현되어 자국 없는 풀이 기울지 않는다.
    /// 그래픽카드 방식을 지원하지 않는 장치에서 쓴다(Docs/설계/172번 §7). 누르기·복원 규칙과 상수는 BattleGrassTrail.shader에도 똑같이 있다 - 한쪽을 고치면 다른 쪽도 고친다.
    /// </summary>
    internal sealed class CpuBattleGrassTrailMap : IBattleGrassTrailMap
    {
        private const float CellSize = 0.25f;
        private const int Channels = 4;
        // 풀이 눌리는 빠르기(세기/초)와 눕는 방향이 도는 빠르기(도/초). 바로 바꾸면 발이 지나가는 순간 풀이 반대로 튄다.
        private const float PressSpeed = 8f;
        private const float TurnSpeed = 570f;
        private const float MinDistance = 1e-3f;

        private readonly List<int> activeCells = new();
        private Vector2[] values = new Vector2[0];
        // 이번 갱신에서 칸을 가장 세게 누르는 것 - 갱신이 끝나면 0으로 되돌린다.
        private Vector2[] targets = new Vector2[0];
        private bool[] isActive = new bool[0];
        private sbyte[] pixels = new sbyte[0];
        private Texture2D texture;
        private Vector2 min;
        private int size;
        private float reach;
        private float recoverSeconds;

        public Texture Texture => texture;
        internal int ActiveCellCount => activeCells.Count;

        public void Reset(Vector2 fieldMin, float fieldSize, float reach, float recoverSeconds)
        {
            min = fieldMin;
            this.reach = Mathf.Max(0.01f, reach);
            this.recoverSeconds = Mathf.Max(0.01f, recoverSeconds);
            var needed = Mathf.Max(1, Mathf.RoundToInt(fieldSize / CellSize));
            if (texture == null || needed != size)
            {
                Dispose();
                size = needed;
                values = new Vector2[size * size];
                targets = new Vector2[size * size];
                isActive = new bool[size * size];
                pixels = new sbyte[size * size * Channels];
                texture = new Texture2D(size, size, GraphicsFormat.R8G8B8A8_SNorm, TextureCreationFlags.None)
                {
                    name = "BattleGrassTrail", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
            }
            else
            {
                foreach (var cell in activeCells)
                {
                    values[cell] = Vector2.zero;
                    isActive[cell] = false;
                    WritePixel(cell, Vector2.zero);
                }
            }
            activeCells.Clear();
            Upload();
        }

        public void Advance(IReadOnlyList<GrassPusher> pushers, float deltaTime)
        {
            if (texture == null || deltaTime <= 0f) return;
            for (var i = 0; i < pushers.Count; i++) Press(pushers[i]);

            var changed = false;
            for (var i = activeCells.Count - 1; i >= 0; i--)
            {
                var cell = activeCells[i];
                var value = Vector2.MoveTowards(values[cell], Vector2.zero, deltaTime / recoverSeconds);
                var target = targets[cell];
                targets[cell] = Vector2.zero;
                // 남아 있는 자국보다 약하면 덮지 않는다(§5.2) - 옆을 스친 유닛이 방금 눌린 자국을 지우지 않게.
                if (target.sqrMagnitude > value.sqrMagnitude) value = PressToward(values[cell], target, deltaTime);
                values[cell] = value;
                changed |= WritePixel(cell, value);
                if (value != Vector2.zero || target != Vector2.zero) continue;
                isActive[cell] = false;
                activeCells[i] = activeCells[^1];
                activeCells.RemoveAt(activeCells.Count - 1);
            }
            if (changed) Upload();
        }

        public void Dispose()
        {
            if (texture == null) return;
            if (Application.isPlaying) Object.Destroy(texture);
            else Object.DestroyImmediate(texture);
            texture = null;
        }

        private void Press(GrassPusher pusher)
        {
            var center = pusher.Position - min;
            var radius = pusher.BodyRadius + reach;
            var x0 = Mathf.Max(0, Mathf.FloorToInt((center.x - radius) / CellSize));
            var x1 = Mathf.Min(size - 1, Mathf.FloorToInt((center.x + radius) / CellSize));
            var y0 = Mathf.Max(0, Mathf.FloorToInt((center.y - radius) / CellSize));
            var y1 = Mathf.Min(size - 1, Mathf.FloorToInt((center.y + radius) / CellSize));
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    var offset = new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize) - center;
                    var distance = offset.magnitude;
                    if (distance >= radius) continue;
                    var outside = Mathf.Max(0f, distance - pusher.BodyRadius) / reach;
                    var strength = 1f - outside * outside;
                    var cell = y * size + x;
                    if (strength * strength <= targets[cell].sqrMagnitude) continue;
                    targets[cell] = DirectionFor(offset, distance, values[cell]) * strength;
                    if (isActive[cell]) continue;
                    isActive[cell] = true;
                    activeCells.Add(cell);
                }
            }
        }

        // 세기와 방향을 따로 바꾼다 - 벡터를 그대로 옮기면 반대 방향으로 바뀔 때 0을 지나 방금 만든 자국이 지워진다.
        private static Vector2 PressToward(Vector2 current, Vector2 target, float deltaTime)
        {
            var strength = target.magnitude;
            var now = current.magnitude;
            if (now < MinDistance) return target * (Mathf.Min(strength, PressSpeed * deltaTime) / strength);
            // 평면 각도로 돌린다 - Vector3.RotateTowards는 정반대 방향이면 화면 밖 축으로 돌아 평면에서는 방향이 바뀌지 않는다.
            var from = Mathf.Atan2(current.y, current.x) * Mathf.Rad2Deg;
            var to = Mathf.Atan2(target.y, target.x) * Mathf.Rad2Deg;
            var angle = Mathf.MoveTowardsAngle(from, to, TurnSpeed * deltaTime) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.MoveTowards(now, strength, PressSpeed * deltaTime);
        }

        // 발 정중앙은 바깥이 없다 - 이미 누운 방향을 유지하고, 없으면 화면 앞쪽으로 눕혀 유닛을 가리지 않게 한다.
        private static Vector2 DirectionFor(Vector2 offset, float distance, Vector2 current)
        {
            if (distance > MinDistance) return offset / distance;
            return current != Vector2.zero ? current.normalized : Vector2.down;
        }

        private bool WritePixel(int cell, Vector2 value)
        {
            var x = (sbyte)Mathf.RoundToInt(value.x * 127f);
            var y = (sbyte)Mathf.RoundToInt(value.y * 127f);
            var strength = (sbyte)Mathf.RoundToInt(Mathf.Min(1f, value.magnitude) * 127f);
            var i = cell * Channels;
            if (pixels[i] == x && pixels[i + 1] == y && pixels[i + 2] == strength) return false;
            pixels[i] = x;
            pixels[i + 1] = y;
            pixels[i + 2] = strength;
            return true;
        }

        private void Upload()
        {
            texture.SetPixelData(pixels, 0);
            texture.Apply(false);
        }
    }
}
