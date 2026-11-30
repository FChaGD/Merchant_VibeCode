using UnityEngine;

namespace Game.Core
{
    /// <summary>아군 진영 정의 - 직업 대표 캐릭터 스탯(테이블 첫 행, 설계 54번 §6.3)을 기본 스탯으로 쓰고, 전투 유닛에는 방향성 지시 전술 행동을 부여한다.</summary>
    public class BattleTestAllySide : IBattleTestSide
    {
        private readonly IClassRepresentativeStatProvider statProvider;
        private readonly IDamageFormula damageFormula;
        private readonly IUnitSpatialQuery spatialQuery;
        // 직업별 캐릭터 애니메이션(설계 123 §5.3, 126 Animator 전환) - 시험 적용이라 배틀 테스트 씬에서만 넘긴다. null이면 전부 기존 도형 표시.
        // 유닛 시각 정의 - 시뮬레이션 규칙이 주입 받은 것을 넘긴다(설계 130 검진 8번).
        private IUnitVisualReader art = UnitArtSource.None;

        public bool IsAlly => true;
        public BattleTestRoster Roster { get; } = new();
        public PartyMorale Morale { get; private set; }
        public MoraleWaveCoordinator WaveCoordinator { get; private set; }

        public BattleTestAllySide(IClassRepresentativeStatProvider statProvider, IDamageFormula damageFormula, IUnitSpatialQuery spatialQuery)
        {
            this.statProvider = statProvider;
            this.damageFormula = damageFormula;
            this.spatialQuery = spatialQuery;
        }

        public void SetVisualReader(IUnitVisualReader reader) => art = reader ?? UnitArtSource.None;

        public void BeginBattle(float fieldRadius)
        {
            Morale = new PartyMorale();
            WaveCoordinator = new MoraleWaveCoordinator(fieldRadius);
        }

        public BattleUnitStats GetDefaultStats(BattleTestUnitKind kind) => statProvider.GetRepresentativeStats(kind.ToMercenaryClass());

        public BattleCharacterUnit CreatePreviewUnit(BattleTestRoster.Entry entry)
        {
            var stats = entry.StatsOverride ?? GetDefaultStats(entry.Kind);
            var (controller, facings, projectileArt) = FindArt(entry.Kind);
            return new BattleCharacterUnit(entry.Position, isAlly: true, stats, damageFormula, new PartyMorale(), new MoraleWaveCoordinator(0f), spatialQuery, 0f,
                icon: art.ArtPlaceholderOf(UnitKindKey(entry.Kind)), animatorController: controller, artFacings: facings, projectileArt: projectileArt);
        }

        public BattleCharacterUnit CreateBattleUnit(BattleTestRoster.Entry entry, BattleTestBattleContext context)
        {
            var stats = entry.StatsOverride ?? GetDefaultStats(entry.Kind);
            var (controller, facings, projectileArt) = FindArt(entry.Kind);
            var tacticsBehaviors = BuildTacticsBehaviors(entry, context);
            return new BattleCharacterUnit(entry.Position, isAlly: true, stats, damageFormula, Morale, WaveCoordinator, spatialQuery, context.FleeTravelDistance, tacticsBehaviors,
                icon: art.ArtPlaceholderOf(UnitKindKey(entry.Kind)), animatorController: controller, attackTiming: art.ReadTiming(UnitKindKey(entry.Kind), controller), artFacings: facings,
                projectileLauncher: context.ProjectileLauncher, projectileArt: projectileArt);
        }

        private (AnimatorOverrideController controller, UnitArtFacings facings, UnitProjectileArt projectileArt) FindArt(BattleTestUnitKind kind) => art.Find(UnitKindKey(kind));

        private static string UnitKindKey(BattleTestUnitKind kind) => kind.ToMercenaryClass();

        // 배치 슬롯 좌표 대신 드롭 좌표를 그대로 HomePosition으로 쓴다 - 자유 배치라 "슬롯"이라는
        // 개념이 없을 뿐, 방향성 지시가 참조하는 의미(그 유닛이 원래 있어야 할 자리)는 동일하다.
        private UnitTacticsBehaviors BuildTacticsBehaviors(BattleTestRoster.Entry entry, BattleTestBattleContext context)
        {
            if (context.TacticsProfileResolver == null) return null;

            var profile = context.TacticsProfileResolver.Resolve(entry.Kind.ToMercenaryClass(), entry.Position);
            return UnitTacticsBehaviorsFactory.Build(
                profile, context.StandardActivityRadius, context.FieldRadius, spatialQuery,
                context.FrontlineCoordinator, context.RangedSurroundCoordinator);
        }
    }
}
