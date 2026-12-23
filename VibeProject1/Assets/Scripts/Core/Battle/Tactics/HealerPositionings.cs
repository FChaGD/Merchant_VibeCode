using UnityEngine;

namespace Game.Core
{
    /// <summary>후방 유지(기본) - 아군을 사이에 두고 적의 반대편, 사거리 안에 선다.</summary>
    public sealed class KeepRearHealerPositioning : IHealerPositioning
    {
        public bool CanTarget(Vector2 homePosition, Vector2 allyPosition, float range) => true;

        public Vector2 ComputeMoveTarget(Vector2 selfPosition, IDamageable healTarget, IDamageable anchor, IDamageable threat, float range, Vector2 homePosition)
        {
            if (anchor == null) return selfPosition;

            var away = threat != null ? anchor.Position - threat.Position : Vector2.zero;
            // 등질 적이 없거나 겹쳐 있으면 방향을 정할 수 없다 - 사거리 안만 유지한다.
            if (away.sqrMagnitude <= 0.0001f) return (anchor.Position - selfPosition).magnitude > range ? anchor.Position : selfPosition;

            var rear = anchor.Position + away.normalized * (range * TacticsTuning.HealerRearRangeRatio);
            // 아군·적이 조금씩 움직일 때마다 따라 떨리지 않게 허용 오차 안이면 멈춘다.
            return (rear - selfPosition).magnitude <= TacticsTuning.HealerRearToleranceMeters ? selfPosition : rear;
        }
    }

    /// <summary>접근 회복 - 대상이 사거리 밖일 때만 다가가고 닿으면 멈춘다.</summary>
    public sealed class ApproachHealerPositioning : IHealerPositioning
    {
        public bool CanTarget(Vector2 homePosition, Vector2 allyPosition, float range) => true;

        public Vector2 ComputeMoveTarget(Vector2 selfPosition, IDamageable healTarget, IDamageable anchor, IDamageable threat, float range, Vector2 homePosition)
            => anchor != null && (anchor.Position - selfPosition).magnitude > range ? anchor.Position : selfPosition;
    }

    /// <summary>
    /// 자리 사수 - 배치 위치에서 사거리 안의 아군만 회복한다. 자기 보호로 밀려났을 때 대상이 사거리 안이면 그 자리에서 회복하고 아니면 배치 위치로
    /// 돌아간다(원거리딜러 자리 사수와 같은 규칙, 기획 19). 회복 대상이 없을 때도 돌아간다.
    /// </summary>
    public sealed class StationaryHealerPositioning : IHealerPositioning
    {
        public bool CanTarget(Vector2 homePosition, Vector2 allyPosition, float range) => (allyPosition - homePosition).sqrMagnitude <= range * range;

        public Vector2 ComputeMoveTarget(Vector2 selfPosition, IDamageable healTarget, IDamageable anchor, IDamageable threat, float range, Vector2 homePosition)
            => healTarget != null && (healTarget.Position - selfPosition).magnitude <= range ? selfPosition : homePosition;
    }
}
