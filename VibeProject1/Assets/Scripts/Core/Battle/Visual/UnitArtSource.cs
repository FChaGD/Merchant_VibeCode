using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 유닛 종류 키(아군 직업 "Warrior"·적 타입 "Marauder")로 라이브러리 항목에서 그림 힌트(Override·상태별 그림 방향·화살 그림)와 타격 값을 꺼낸다.
    /// 배틀 테스트 전용이던 것을 실제 전투·정비창도 쓰도록 전투 공용으로 옮겼다(설계 129 §5.2) - 실제 게임이 디버그 씬 코드에 의존하지 않게.
    /// 방향별 클립 타이밍이 Unity 수정으로 어긋나면 종류마다 한 번만 경고하고 기본 클립 값을 쓴다(설계 127 §5.4).
    /// 아이콘·그림 대체 도형도 같은 항목에서 읽는다(설계 130) - 표시 지점마다 따로 두던 도형 대응을 없애 그림·아이콘 교체가 전 지점에 같이 반영되게.
    /// </summary>
    public sealed class UnitArtSource : IUnitVisualReader
    {
        /// <summary>라이브러리 없음 - 조회 서비스를 받지 못한 소비자(옛 씬·테스트 직접 생성)가 null 대신 쓴다. 전부 그림·도형 없음.</summary>
        public static readonly IUnitVisualReader None = new UnitArtSource(null);

        /// <summary>정비창·배틀 테스트 UI에서 그림 대체 도형(흰색)에 곱하는 색 - 예전 파란 도형 아이콘과 같은 색(설계 130 §6.5).</summary>
        public static readonly Color UiPlaceholderTint = new(60f / 255f, 130f / 255f, 246f / 255f, 1f);

        private readonly UnitAnimatorLibrary library;
        private readonly HashSet<string> warnedKinds = new();
        // 종류별 투사체 그림 힌트 - 유닛마다 새로 만들지 않는다.
        private readonly Dictionary<string, UnitProjectileArt> projectileArts = new();
        // 종류별 공격 이펙트 힌트 - 투사체 그림과 같이 한 번만 감싼다.
        private readonly Dictionary<string, UnitAttackEffectArt> attackEffects = new();

        // 후보 수를 받아 0 이상 후보 수 미만을 돌려준다 - 테스트가 고정값으로 검증할 수 있게 바꿔 끼운다.
        private readonly Func<int, int> roll;

        // library null이면 전부 그림 없음(기존 도형·아이콘).
        public UnitArtSource(UnitAnimatorLibrary library, Func<int, int> roll = null)
        {
            this.library = library;
            this.roll = roll ?? (count => UnityEngine.Random.Range(0, count));
        }

        public string PickArtKind(string unitKind)
        {
            var candidates = ArtKindsOf(unitKind);
            return candidates.Count == 1 ? candidates[0] : candidates[roll(candidates.Count)];
        }

        public IReadOnlyList<string> ArtKindsOf(string unitKind)
        {
            var entry = FindEntry(unitKind);
            if (entry == null || entry.VariantKinds.Count == 0) return new[] { unitKind };

            // 그림이 없는 후보는 뺀다 - 뽑히면 그 유닛만 대체 도형으로 나온다.
            var candidates = new List<string>(entry.VariantKinds.Count + 1);
            if (entry.ControllerFor(Mode) != null) candidates.Add(unitKind);
            foreach (var kind in entry.VariantKinds)
                if (FindEntry(kind)?.ControllerFor(Mode) != null) candidates.Add(kind);
            if (candidates.Count == 0) candidates.Add(unitKind);
            return candidates;
        }

        public UnitCombatArt Find(string unitKind)
        {
            var entry = FindEntry(unitKind);
            var controller = entry?.ControllerFor(Mode);
            if (controller == null) return default;
            var rig = entry.RigFor(Mode);
            return new UnitCombatArt(controller, entry.Facings, rig, ProjectileArtOf(unitKind, entry), rig != null ? AttackEffectOf(unitKind, entry) : null);
        }

        /// <summary>그림 자리용 - 그림(있으면)과 대체 도형을 함께.</summary>
        public UnitArtVisual ArtOf(string unitKind)
        {
            var art = Find(unitKind);
            return new UnitArtVisual(art.Controller, art.Facings, ArtPlaceholderOf(unitKind), art.Rig);
        }

        // 파츠 방식(파츠 프리팹 있음)일 때만 부른다 - 프레임 그림에는 궤적이 이미 그려져 있어 따로 띄우면 두 번 보인다(설계 155 §2).
        private UnitAttackEffectArt AttackEffectOf(string unitKind, UnitAnimatorLibrary.Entry entry)
        {
            if (entry.AttackEffectSprites.Count == 0) return null;
            if (!attackEffects.TryGetValue(unitKind, out var art))
                attackEffects[unitKind] = art = new UnitAttackEffectArt(entry.AttackEffectSprites);
            return art;
        }

        /// <summary>아이콘 에셋(목록·팔레트). 항목·라이브러리가 없으면 null.</summary>
        public Sprite IconOf(string unitKind) => FindEntry(unitKind)?.Icon;

        /// <summary>그림이 없을 때 그림 자리에 쓰는 흰 도형. 항목·라이브러리가 없으면 null(표시 쪽 현행 폴백).</summary>
        public Sprite ArtPlaceholderOf(string unitKind) => FindEntry(unitKind)?.ArtPlaceholder;

        // 그림 방식은 에셋 값 그대로 읽는다 - 실행 중 전환은 없고(설계 153 §6.1) 조회마다 값 하나 읽는 비용뿐이다.
        private UnitArtMode Mode => library != null ? library.ArtMode : UnitArtMode.Frames;

        private UnitAnimatorLibrary.Entry FindEntry(string unitKind) => library != null ? library.FindEntry(unitKind) : null;

        private UnitProjectileArt ProjectileArtOf(string unitKind, UnitAnimatorLibrary.Entry entry)
        {
            if (entry.ProjectileSprite == null) return null;
            if (!projectileArts.TryGetValue(unitKind, out var art))
                projectileArts[unitKind] = art = new UnitProjectileArt(entry.ProjectileSprite, entry.ProjectileLaunchOffset);
            return art;
        }

        public UnitAttackTiming ReadTiming(string unitKind, RuntimeAnimatorController controller)
        {
            if (controller == null) return default;
            var mismatch = UnitAttackTimingReader.FindMismatch(controller);
            if (mismatch != null && warnedKinds.Add(unitKind))
                Debug.LogWarning($"[유닛 애니메이션] {unitKind}: {mismatch} - 판정은 기본 공격 클립 값을 쓴다(설계 127 §5.4). Animation 창에서 맞춰라.");
            return UnitAttackTimingReader.Read(controller);
        }
    }
}
