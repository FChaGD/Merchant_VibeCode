using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 유닛의 위치를 칸으로 나눠 두고 한 점 주변의 유닛만 골라 준다 - 유닛마다 전원을 훑으면 비용이 유닛 수의 제곱으로 는다.
    /// 유닛은 한 틱 안에서 차례로 움직이고 뒤 유닛은 앞 유닛의 새 위치를 봐야 하므로, 틱마다 다시 만들지 않고 움직인 유닛만 옮긴다.
    /// </summary>
    public sealed class UnitCrowdGrid
    {
        // 가장 넓은 검색 반경(2.6m)의 절반. 더 크면 뭉친 전투에서 걸러지는 유닛이 적고, 더 작으면 훑을 칸이 는다.
        private const float CellSize = 1.3f;
        // 전장보다 넓은 한 변 약 166m. 벗어난 유닛은 가장자리 칸에 넣는다 - 검색 범위도 같은 식으로 잘리므로 빠지지 않는다.
        private const int Side = 128;
        private const int None = -1;

        private struct Entry
        {
            public Vector2 Position;
            public int Cell;
            public int Previous;
            public int Next;
        }

        private readonly int[] heads = new int[Side * Side];
        private Entry[] entries = new Entry[64];
        private int[] found = new int[64];
        private int count;

        public UnitCrowdGrid() => Array.Fill(heads, None);

        /// <summary>넣은 순서가 번호가 된다(0부터).</summary>
        public int Add(Vector2 position)
        {
            if (count == entries.Length)
            {
                Array.Resize(ref entries, count * 2);
                Array.Resize(ref found, count * 2);
            }
            Link(count, position, CellOf(position));
            return count++;
        }

        public void Move(int id, Vector2 position)
        {
            var cell = CellOf(position);
            if (entries[id].Cell == cell)
            {
                entries[id].Position = position;
                return;
            }
            Remove(id);
            Link(id, position, cell);
        }

        public void Remove(int id)
        {
            ref var entry = ref entries[id];
            if (entry.Cell == None) return;
            if (entry.Previous == None) heads[entry.Cell] = entry.Next;
            else entries[entry.Previous].Next = entry.Next;
            if (entry.Next != None) entries[entry.Next].Previous = entry.Previous;
            entry.Cell = None;
        }

        /// <summary>
        /// 반경 안의 유닛 번호. 다음 호출 때 덮어쓰는 버퍼라 바로 써야 한다. 번호순으로 돌려준다 - 칸 순서대로 주면 합산·동률 처리 순서가 유닛이 선 칸에 따라 달라진다.
        /// </summary>
        public ReadOnlySpan<int> FindWithin(Vector2 point, float radius)
        {
            var foundCount = 0;
            var maxColumn = Coordinate(point.x + radius);
            var maxRow = Coordinate(point.y + radius);
            var minColumn = Coordinate(point.x - radius);
            for (var row = Coordinate(point.y - radius); row <= maxRow; row++)
            {
                for (var column = minColumn; column <= maxColumn; column++)
                {
                    for (var id = heads[row * Side + column]; id != None; id = entries[id].Next)
                    {
                        if ((entries[id].Position - point).sqrMagnitude > radius * radius) continue;
                        // 한 번에 찾는 수가 적어 삽입 정렬이 싸다.
                        var slot = foundCount++;
                        for (; slot > 0 && found[slot - 1] > id; slot--) found[slot] = found[slot - 1];
                        found[slot] = id;
                    }
                }
            }
            return new ReadOnlySpan<int>(found, 0, foundCount);
        }

        private void Link(int id, Vector2 position, int cell)
        {
            var next = heads[cell];
            entries[id] = new Entry { Position = position, Cell = cell, Previous = None, Next = next };
            if (next != None) entries[next].Previous = id;
            heads[cell] = id;
        }

        private static int CellOf(Vector2 position) => Coordinate(position.y) * Side + Coordinate(position.x);

        private static int Coordinate(float value) => Mathf.Clamp(Mathf.FloorToInt(value / CellSize) + Side / 2, 0, Side - 1);
    }
}
