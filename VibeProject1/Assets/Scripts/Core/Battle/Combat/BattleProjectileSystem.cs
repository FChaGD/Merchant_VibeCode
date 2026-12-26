using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>원거리 유닛이 타격 시점에 쓰는 발사 창구(설계 128 §5.2) - 유닛은 투사체 갱신·화면 이벤트를 볼 필요가 없다(ISP).</summary>
    public interface IProjectileLauncher
    {
        /// <param name="attack">발사 시점 공격력 - 비행 중 발사자가 죽거나 바뀌어도 이 값으로 계산한다(사용자 확정).</param>
        void Launch(IBattleCombatant shooter, IDamageable target, float attack);
    }

    /// <summary>
    /// 비행 중인 투사체 하나. 화면이 위치·방향·진행률을 읽는다. 소멸 이벤트 뒤에는 시스템이 다음 발사에 재사용하므로
    /// 화면은 소멸 이벤트를 받은 뒤 이 참조를 더 읽지 않는다.
    /// </summary>
    public sealed class BattleProjectile
    {
        public IBattleCombatant Shooter { get; private set; }
        public IDamageable Target { get; private set; }
        public Vector2 Position { get; private set; }
        // 마지막으로 움직인 방향(단위 벡터) - 화면 회전용. 발사 순간은 대상 쪽.
        public Vector2 Direction { get; private set; }
        // 0(발사) → 1(도착). 대상이 멀어지면 줄 수 있다 - 화면의 활 위치 보정 감쇠용.
        public float Progress { get; private set; }
        // 직전 틱의 위치·진행률 - 화면이 틱 사이를 보간할 때 쓴다(설계 162).
        public Vector2 PreviousPosition { get; private set; }
        public float PreviousProgress { get; private set; }

        private Vector2 aimPoint;
        private float speed;
        private float attack;
        private float launchDistance;

        internal void Reset(IBattleCombatant shooter, IDamageable target, float attackValue)
        {
            Shooter = shooter;
            Target = target;
            Position = shooter.Position;
            aimPoint = target.Position;
            speed = ProjectileTuning.SpeedFor(shooter.Range);
            attack = attackValue;
            var toTarget = aimPoint - Position;
            launchDistance = toTarget.magnitude;
            Direction = launchDistance > 0f ? toTarget / launchDistance : Vector2.right;
            Progress = 0f;
            PreviousPosition = Position;
            PreviousProgress = 0f;
        }

        /// <summary>한 틱 이동. 도착하면 true - 남은 거리가 이번 이동 거리 이하일 때(충돌 반경 없음).</summary>
        internal bool Advance(float deltaTime)
        {
            PreviousPosition = Position;
            PreviousProgress = Progress;
            // 대상이 살아 있는 동안만 따라간다(유도). 사망·디스폰 뒤에는 마지막 위치로 날아가 사라진다(기획 122 §9.3).
            if (Target.IsAlive) aimPoint = Target.Position;
            var toAim = aimPoint - Position;
            var remaining = toAim.magnitude;
            var step = speed * deltaTime;
            if (remaining <= step)
            {
                Position = aimPoint;
                Progress = 1f;
                return true;
            }
            Direction = toAim / remaining;
            Position += Direction * step;
            Progress = launchDistance > 0f ? Mathf.Clamp01(1f - (remaining - step) / launchDistance) : 1f;
            return false;
        }

        internal float Attack => attack;

        internal void Clear()
        {
            Shooter = null;
            Target = null;
        }
    }

    /// <summary>
    /// 전투 하나의 투사체를 소유·갱신한다(설계 128 §4 A안). 화살 수명을 발사자와 떼어 둬야 궁수가 죽어도 쏜 화살이 도착해 피해를 준다(기획 122 §9.3).
    /// 전투 규칙(배틀 테스트·Field)이 전투마다 하나 만들어 유닛에는 발사 창구로, 루프에는 갱신 대상으로 넘긴다. 루프가 유닛 갱신 뒤 Tick한다.
    /// 도착 때 대상이 살아 있어야(IsAlive) 피해 - 화면 밖으로 이동 중인 도주 유닛은 디스폰 전까지 살아 있어 피해를 받는다(사용자 확정).
    /// </summary>
    public sealed class BattleProjectileSystem : IProjectileLauncher
    {
        private readonly IDamageFormula damageFormula;
        private readonly List<BattleProjectile> active = new();
        // 소멸한 투사체를 다음 발사에 재사용 - 공격마다 할당하지 않는다.
        private readonly Stack<BattleProjectile> free = new();

        /// <summary>발사 - 화면이 화살 뷰를 꺼낸다.</summary>
        public event Action<BattleProjectile> OnLaunched;
        /// <summary>소멸(도착 또는 빗나감) - 두 번째 값은 피해를 줬는지. 화면이 화살 뷰를 돌려놓는다. 이 이벤트 뒤 투사체는 재사용된다.</summary>
        public event Action<BattleProjectile, bool> OnFinished;

        public IReadOnlyList<BattleProjectile> Active => active;
        // 전투 결과 확정 뒤에는 false - 남은 화살은 끝까지 날아가 사라지되 피해를 주지 않는다(결과 정산과 화면이 어긋나지 않게).
        public bool DamageEnabled { get; private set; } = true;

        public void DisableDamage() => DamageEnabled = false;

        public BattleProjectileSystem(IDamageFormula damageFormula) => this.damageFormula = damageFormula;

        public void Launch(IBattleCombatant shooter, IDamageable target, float attack)
        {
            var projectile = free.Count > 0 ? free.Pop() : new BattleProjectile();
            projectile.Reset(shooter, target, attack);
            active.Add(projectile);
            OnLaunched?.Invoke(projectile);
        }

        public void Tick(float deltaTime)
        {
            // 도착 피해가 사망·사기 파동 같은 이벤트를 연쇄해도 이 목록은 바뀌지 않는다(발사는 유닛 Tick에서만) - 그래도 제거는 순회 뒤에 몰아서 한다.
            var finishedAny = false;
            for (var i = 0; i < active.Count; i++)
            {
                var projectile = active[i];
                if (!projectile.Advance(deltaTime)) continue;
                var hit = DamageEnabled && projectile.Target.IsAlive;
                if (hit)
                    projectile.Target.TakeDamage(damageFormula.ComputeDamage(projectile.Attack, projectile.Target.Defense), projectile.Shooter);
                OnFinished?.Invoke(projectile, hit);
                projectile.Clear();
                free.Push(projectile);
                active[i] = null;
                finishedAny = true;
            }
            if (finishedAny) active.RemoveAll(p => p == null);
        }
    }
}
