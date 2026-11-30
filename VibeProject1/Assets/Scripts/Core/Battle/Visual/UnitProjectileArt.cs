using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 원거리 유닛의 투사체 그림(설계 128 §5.5) - 그림 힌트(Override Controller)와 같은 성격으로 시뮬레이션 유닛이 들고만 있고 화면이 읽는다.
    /// 그림이 없는 원거리 유닛(Field 등)은 null - 화면이 기존 도형으로 대체한다.
    /// </summary>
    public sealed class UnitProjectileArt
    {
        public Sprite Sprite { get; }
        // 반전 안 된 공격 그림 기준, 유닛 중심에서 활(발사 위치)까지(미터). 반전 공격이면 화면이 x를 뒤집는다. 판정 위치와 무관한 표시 보정.
        public Vector2 LaunchOffset { get; }

        public UnitProjectileArt(Sprite sprite, Vector2 launchOffset)
        {
            Sprite = sprite;
            LaunchOffset = launchOffset;
        }
    }
}
