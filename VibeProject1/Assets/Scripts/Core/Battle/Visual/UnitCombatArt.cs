using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 유닛 하나의 그림 힌트 묶음 - 시각 정의 조회(IUnitVisualReader)가 만들고 시뮬레이션 유닛은 들고만 있으며 화면이 읽는다.
    /// 힌트가 늘어도 유닛을 만드는 쪽(전투 규칙·배틀 테스트)을 고치지 않게 값마다 넘기지 않고 하나로 전달한다.
    /// 그림이 없는 유닛은 default(전부 비어 있음) - 화면이 기존 도형으로 표시한다. 판정 타이밍은 여기 넣지 않고 UnitAttackTiming 값으로 따로 넘긴다.
    /// </summary>
    public readonly struct UnitCombatArt
    {
        /// <summary>캐릭터 Override Controller(설계 126 §5.4). 그림이 없으면 null.</summary>
        public RuntimeAnimatorController Controller { get; }
        /// <summary>상태별 기본 클립의 그림 방향(설계 127 §5.1, 129 §5.2) - 방향 반전을 고를 때만 쓴다.</summary>
        public UnitArtFacings Facings { get; }
        /// <summary>파츠 방식의 파츠 프리팹(설계 153 §6.1). 프레임·그림 없음이면 null.</summary>
        public GameObject Rig { get; }
        /// <summary>투사체 그림(설계 128 §5.5). 근거리·그림 없는 원거리 유닛은 null.</summary>
        public UnitProjectileArt Projectile { get; }
        /// <summary>근접 공격 궤적 그림(설계 155 §5.3) - 파츠 방식이고 그림이 있을 때만. 프레임 그림에는 궤적이 이미 그려져 있다.</summary>
        public UnitAttackEffectArt AttackEffect { get; }

        public UnitCombatArt(RuntimeAnimatorController controller, UnitArtFacings facings = default, GameObject rig = null,
            UnitProjectileArt projectile = null, UnitAttackEffectArt attackEffect = null)
        {
            Controller = controller;
            Facings = facings;
            Rig = rig;
            Projectile = projectile;
            AttackEffect = attackEffect;
        }
    }
}
