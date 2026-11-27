namespace Game.Core
{
    /// <summary>
    /// 전투 바닥 배치 맵 1장(Docs/설계/121번 §4.1). 칸이 아니라 격자 꼭짓점마다 재질 여부만 담는다 - 칸마다 그림을 바꿔 끼우면 칸 경계가
    /// 직선으로 드러나서(설계 120 인게임 A4), 그림 선택·경계 모양은 셰이더가 꼭짓점 보간으로 정한다. 꼭짓점 좌표 (vx, vy), vy가 위쪽.
    /// 시드는 셰이더의 육각 오프셋·흙 변형 해시에 들어가 같은 맵은 언제 다시 써도 같은 모습이 된다.
    /// </summary>
    public sealed class BattleFloorMap
    {
        // 꽃 꼭짓점은 잡초 비트도 함께 켠다 - 고정 순서(잡초 위에 꽃)에서 꽃 지대 가장자리가 잡초로 감싸진다(기획 119 §11.3).
        public const byte WeedBit = 1;
        public const byte FlowerBit = 2;
        public const byte DirtBit = 4;

        private readonly byte[] vertexFlags;

        public int Size { get; }
        public int VertexCount => Size + 1;
        public int Seed { get; }

        public BattleFloorMap(int size, byte[] vertexFlags, int seed)
        {
            Size = size;
            this.vertexFlags = vertexFlags;
            Seed = seed;
        }

        public byte GetFlags(int vx, int vy) => vertexFlags[vy * VertexCount + vx];
        public bool IsWeed(int vx, int vy) => (GetFlags(vx, vy) & WeedBit) != 0;
        public bool IsFlower(int vx, int vy) => (GetFlags(vx, vy) & FlowerBit) != 0;
        public bool IsDirt(int vx, int vy) => (GetFlags(vx, vy) & DirtBit) != 0;
    }
}
