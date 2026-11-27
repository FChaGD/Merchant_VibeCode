using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 전투마다 쓸 맵과 잘라낼 위치를 고른다(기획 119 §4.4, Docs/설계/120번 §5.2). 아직 안 쓴 맵을 먼저 쓰고, 전부 쓰면 그중 랜덤이다.
    /// 잘라낼 왼쪽 아래 칸은 범위가 맵 안에 들어가는 위치 중 랜덤.
    /// </summary>
    public sealed class BattleFloorMapPicker
    {
        private readonly int mapCount;
        private readonly System.Random random;
        private readonly List<int> unused = new();

        public BattleFloorMapPicker(int mapCount, System.Random random)
        {
            this.mapCount = mapCount;
            this.random = random;
            for (var i = 0; i < mapCount; i++) unused.Add(i);
        }

        public int NextMapIndex()
        {
            if (mapCount <= 0) return -1;
            if (unused.Count == 0) return random.Next(mapCount);
            var pick = unused[0];
            unused.RemoveAt(0);
            return pick;
        }

        /// <summary>맵 크기 mapSize 안에서 한 변 cropSize짜리 범위의 시작 칸(0 ~ mapSize − cropSize). 범위가 맵보다 크면 0.</summary>
        public int NextCropOrigin(int mapSize, int cropSize) => cropSize >= mapSize ? 0 : random.Next(mapSize - cropSize + 1);
    }
}
