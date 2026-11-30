using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 한 유닛 종류의 모든 동작 프레임을 같은 캔버스 크기·픽셀 밀도·기준점 픽셀 위치로 맞추는 계산(설계 129 §5.5).
    /// 클립마다 밀도(몸 높이 1m 기준)·그림 크기·기준점이 달라 UGUI Image(기준점을 무시)로 그리면 동작 전환 때 캐릭터가 튄다 - 에셋 자체를 고쳐 없앤다.
    /// 밀도는 가장 낮은 값으로 맞춰 축소만 한다(확대 없음 - 화질 손실 최소). 에디터 도구(UnitClipNormalizer)가 쓰고, 계산만 떼어 EditMode로 검증한다.
    /// </summary>
    public static class UnitClipNormalizeMath
    {
        public readonly struct Frame
        {
            public readonly Vector2Int Size;
            public readonly Vector2 Pivot01;
            public readonly float Ppu;

            public Frame(Vector2Int size, Vector2 pivot01, float ppu)
            {
                Size = size;
                Pivot01 = pivot01;
                Ppu = ppu;
            }
        }

        public readonly struct Placement
        {
            // 축소 후 크기와, 그 그림 왼쪽 아래를 캔버스 어디에 놓는지(px, 아래 원점).
            public readonly Vector2Int ScaledSize;
            public readonly Vector2Int Offset;

            public Placement(Vector2Int scaledSize, Vector2Int offset)
            {
                ScaledSize = scaledSize;
                Offset = offset;
            }
        }

        public sealed class Plan
        {
            public float TargetPpu;
            public Vector2Int Canvas;
            public Vector2 Pivot01;
            public Placement[] Placements;
            // 이미 모든 프레임이 같은 크기·밀도·기준점 - 파일을 쓰지 않는다(재실행 안전).
            public bool AlreadyUniform;
        }

        private const float PivotTolerance = 1e-4f;

        public static Plan Build(IReadOnlyList<Frame> frames)
        {
            if (frames == null || frames.Count == 0) throw new ArgumentException("프레임이 없다");

            var targetPpu = float.MaxValue;
            foreach (var f in frames) targetPpu = Mathf.Min(targetPpu, f.Ppu);

            var scaled = new Vector2Int[frames.Count];
            var pivots = new Vector2Int[frames.Count];
            int maxLeft = 0, maxRight = 0, maxBottom = 0, maxTop = 0;
            for (var i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                var scale = targetPpu / f.Ppu;
                var size = new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(f.Size.x * scale)), Mathf.Max(1, Mathf.RoundToInt(f.Size.y * scale)));
                var pivot = new Vector2Int(Mathf.RoundToInt(f.Pivot01.x * size.x), Mathf.RoundToInt(f.Pivot01.y * size.y));
                scaled[i] = size;
                pivots[i] = pivot;
                maxLeft = Mathf.Max(maxLeft, pivot.x);
                maxRight = Mathf.Max(maxRight, size.x - pivot.x);
                maxBottom = Mathf.Max(maxBottom, pivot.y);
                maxTop = Mathf.Max(maxTop, size.y - pivot.y);
            }

            var canvas = new Vector2Int(maxLeft + maxRight, maxBottom + maxTop);
            var placements = new Placement[frames.Count];
            for (var i = 0; i < frames.Count; i++)
                placements[i] = new Placement(scaled[i], new Vector2Int(maxLeft - pivots[i].x, maxBottom - pivots[i].y));

            return new Plan
            {
                TargetPpu = targetPpu,
                Canvas = canvas,
                Pivot01 = new Vector2((float)maxLeft / canvas.x, (float)maxBottom / canvas.y),
                Placements = placements,
                AlreadyUniform = IsUniform(frames),
            };
        }

        private static bool IsUniform(IReadOnlyList<Frame> frames)
        {
            var first = frames[0];
            foreach (var f in frames)
            {
                if (f.Size != first.Size || !Mathf.Approximately(f.Ppu, first.Ppu)) return false;
                if (Mathf.Abs(f.Pivot01.x - first.Pivot01.x) > PivotTolerance || Mathf.Abs(f.Pivot01.y - first.Pivot01.y) > PivotTolerance) return false;
            }
            return true;
        }

        /// <summary>
        /// 면적 평균 축소 - 대상 한 픽셀이 덮는 원본 영역의 픽셀을 겹친 넓이로 가중 평균한다. 색은 알파를 곱해 평균해(premultiplied)
        /// 투명 가장자리의 검은 색이 번지지 않게 한다. 배열은 Texture2D.GetPixels32 순서(아래 행부터).
        /// </summary>
        public static Color32[] Downscale(Color32[] src, int width, int height, int targetWidth, int targetHeight)
        {
            if (targetWidth == width && targetHeight == height) return (Color32[])src.Clone();
            var dst = new Color32[targetWidth * targetHeight];
            var sx = (float)width / targetWidth;
            var sy = (float)height / targetHeight;
            for (var ty = 0; ty < targetHeight; ty++)
            {
                float y0 = ty * sy, y1 = (ty + 1) * sy;
                var yEnd = Mathf.Min(height, Mathf.CeilToInt(y1));
                for (var tx = 0; tx < targetWidth; tx++)
                {
                    float x0 = tx * sx, x1 = (tx + 1) * sx;
                    var xEnd = Mathf.Min(width, Mathf.CeilToInt(x1));
                    float r = 0f, g = 0f, b = 0f, a = 0f, area = 0f;
                    for (var y = (int)y0; y < yEnd; y++)
                    {
                        var wy = Mathf.Min(y + 1, y1) - Mathf.Max(y, y0);
                        if (wy <= 0f) continue;
                        for (var x = (int)x0; x < xEnd; x++)
                        {
                            var wx = Mathf.Min(x + 1, x1) - Mathf.Max(x, x0);
                            if (wx <= 0f) continue;
                            var w = wx * wy;
                            var c = src[y * width + x];
                            var alpha = c.a / 255f;
                            r += c.r * alpha * w;
                            g += c.g * alpha * w;
                            b += c.b * alpha * w;
                            a += alpha * w;
                            area += w;
                        }
                    }
                    if (a <= 0f || area <= 0f) continue;
                    dst[ty * targetWidth + tx] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r / a), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g / a), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b / a), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(a / area * 255f), 0, 255));
                }
            }
            return dst;
        }

        /// <summary>축소한 그림을 캔버스(투명)의 offset 위치에 복사한다.</summary>
        public static Color32[] Place(Color32[] scaled, Vector2Int scaledSize, Vector2Int canvas, Vector2Int offset)
        {
            var dst = new Color32[canvas.x * canvas.y];
            for (var y = 0; y < scaledSize.y; y++)
            {
                var cy = y + offset.y;
                if (cy < 0 || cy >= canvas.y) continue;
                for (var x = 0; x < scaledSize.x; x++)
                {
                    var cx = x + offset.x;
                    if (cx < 0 || cx >= canvas.x) continue;
                    dst[cy * canvas.x + cx] = scaled[y * scaledSize.x + x];
                }
            }
            return dst;
        }
    }
}
