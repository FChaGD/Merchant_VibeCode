using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 근접 공격 궤적 그림(설계 155 §5.3) - 투사체 그림 힌트와 같은 성격으로 시뮬레이션 유닛이 들고만 있고 화면이 타격 순간 따로 재생한다.
    /// 파츠 방식에서만 있다(프레임 그림에는 궤적이 그려져 있어 두 번 보이지 않게). 그림은 원본 공격 프레임과 같은 캔버스·PPU·피벗이라
    /// 공격자 그림 자리에 같은 배율로 놓으면 원본과 같은 자리에 나온다.
    /// </summary>
    public sealed class UnitAttackEffectArt
    {
        public IReadOnlyList<Sprite> Sprites { get; }

        public UnitAttackEffectArt(IReadOnlyList<Sprite> sprites) => Sprites = sprites;
    }
}
