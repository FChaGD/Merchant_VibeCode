using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 이번 전투에 깔 바닥 - 맵 1장에서 잘라낸 범위(Docs/설계/121번 §3·§5.1). 셰이더는 스플랫 텍스처를 잘라내기 시작 칸만큼 밀어 읽는다 -
    /// 전투마다 텍스처를 새로 올리지 않기 위함. 칸 좌표 (0,0)이 잘라낸 범위의 왼쪽 아래다.
    /// </summary>
    public sealed class BattleFloorLayout
    {
        public BattleFloorSet FloorSet { get; }
        public BattleFloorMap Map { get; }
        public Texture2D Splat { get; }
        public int OriginX { get; }
        public int OriginY { get; }
        public int Size { get; }

        public BattleFloorLayout(BattleFloorSet floorSet, BattleFloorMap map, Texture2D splat, int originX, int originY, int size)
        {
            FloorSet = floorSet;
            Map = map;
            Splat = splat;
            OriginX = originX;
            OriginY = originY;
            Size = size;
        }
    }

    /// <summary>
    /// 바닥 뷰가 전투마다 바닥 배치를 받아 가는 창구(ISP - 뷰는 맵 생성·보관을 조작하지 않는다). 구현은 Bootstrap 상주 맵 매니저.
    /// </summary>
    public interface IBattleFloorLayoutSource
    {
        /// <summary>한 변 tilesPerAxis칸짜리 배치를 꺼낸다. 맵·바닥 세트가 없으면 false - 호출자는 단일 그림으로 물러난다.</summary>
        bool TryTakeLayout(int tilesPerAxis, out BattleFloorLayout layout);
    }
}
