namespace Game.Core
{
    /// <summary>
    /// 전투 바닥 배치 맵 1장(Docs/설계/121번 §4.1). 칸이 아니라 격자 꼭짓점마다 재질 여부와 풀밭 얼룩 값을 담는다 - 칸마다 그림을 바꿔 끼우면 칸 경계가
    /// 직선으로 드러나서(설계 120 인게임 A4), 그림 선택·경계 모양은 셰이더가 꼭짓점 보간으로 정한다. 꼭짓점 좌표 (vx, vy), vy가 위쪽.
    /// 시드는 셰이더의 육각 오프셋·흙 변형 해시에 들어가 같은 맵은 언제 다시 써도 같은 모습이 된다.
    /// </summary>
    public sealed class BattleFloorMap
    {
        public const byte DirtBit = 1;

        private readonly byte[] vertexFlags;
        private readonly byte[] vertexTones;

        public int Size { get; }
        public int VertexCount => Size + 1;
        public int Seed { get; }

        public BattleFloorMap(int size, byte[] vertexFlags, byte[] vertexTones, int seed)
        {
            Size = size;
            this.vertexFlags = vertexFlags;
            this.vertexTones = vertexTones;
            Seed = seed;
        }

        public byte GetFlags(int vx, int vy) => vertexFlags[vy * VertexCount + vx];
        public bool IsDirt(int vx, int vy) => (GetFlags(vx, vy) & DirtBit) != 0;
        /// <summary>풀밭 얼룩 순위(0 = 가장 어두운 쪽, 255 = 가장 밝은 쪽). 순위라서 비율 기준값과 바로 비교한다(Docs/설계/167번 §3).</summary>
        public byte GetTone(int vx, int vy) => vertexTones[vy * VertexCount + vx];
    }
}
