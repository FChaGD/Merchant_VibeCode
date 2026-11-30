using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 배틀 테스트 진영 생성부(아군·적) 공용 - 라이브러리 항목에서 유닛에 넘길 그림 힌트(Override·기본 공격 그림 방향)와 타격 값을 꺼낸다(설계 127 §5.1·§5.4).
    /// 두 진영이 같은 조회·경고를 각자 구현하지 않게 모았다. 방향별 클립 타이밍이 Unity 수정으로 어긋나면 종류마다 한 번만 경고하고 기본 클립 값을 쓴다.
    /// </summary>
    public sealed class BattleTestUnitArtSource
    {
        private readonly UnitAnimatorLibrary library;
        private readonly HashSet<string> warnedKinds = new();
        // 종류별 투사체 그림 힌트 - 유닛마다 새로 만들지 않는다.
        private readonly Dictionary<string, UnitProjectileArt> projectileArts = new();

        // library null이면 전부 그림 없음(기존 도형).
        public BattleTestUnitArtSource(UnitAnimatorLibrary library) => this.library = library;

        public (AnimatorOverrideController controller, UnitArtFacing attackFacing, UnitProjectileArt projectileArt) Find(string unitKind)
        {
            var entry = library != null ? library.FindEntry(unitKind) : null;
            return entry != null ? (entry.Front, entry.AttackFacing, ProjectileArtOf(unitKind, entry)) : (null, UnitArtFacing.Front, null);
        }

        private UnitProjectileArt ProjectileArtOf(string unitKind, UnitAnimatorLibrary.Entry entry)
        {
            if (entry.ProjectileSprite == null) return null;
            if (!projectileArts.TryGetValue(unitKind, out var art))
                projectileArts[unitKind] = art = new UnitProjectileArt(entry.ProjectileSprite, entry.ProjectileLaunchOffset);
            return art;
        }

        public UnitAttackTiming ReadTiming(string unitKind, RuntimeAnimatorController controller)
        {
            var mismatch = UnitAttackTimingReader.FindMismatch(controller);
            if (mismatch != null && warnedKinds.Add(unitKind))
                Debug.LogWarning($"[유닛 애니메이션] {unitKind}: {mismatch} - 판정은 기본 공격 클립 값을 쓴다(설계 127 §5.4). Animation 창에서 맞춰라.");
            return UnitAttackTimingReader.Read(controller);
        }
    }
}
