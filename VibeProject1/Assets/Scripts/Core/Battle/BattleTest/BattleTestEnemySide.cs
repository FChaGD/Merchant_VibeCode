using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 적 진영 정의 - 타입 구성 공급자로 기본 스탯을 조회하고, 전술 행동 없이 타입별 플레이스홀더 아이콘을 쓴다.
    /// 그림 세트가 있는 타입(약탈자 = "Marauder")은 애니메이션 라이브러리에서 적 타입 문자열로 찾아 넘긴다(설계 124 §5.5). 없으면 도형 그대로.
    /// </summary>
    public class BattleTestEnemySide : IBattleTestSide
    {
        private readonly TableEnemyTypeCompositionProvider enemyProvider;
        private readonly IDamageFormula damageFormula;
        private readonly IUnitSpatialQuery spatialQuery;
        // 유닛 시각 정의 - 시뮬레이션 규칙이 주입 받은 것을 넘긴다(설계 130 검진 8번).
        private IUnitVisualReader art = UnitArtSource.None;

        public bool IsAlly => false;
        public BattleTestRoster Roster { get; } = new();
        public PartyMorale Morale { get; private set; }
        public MoraleWaveCoordinator WaveCoordinator { get; private set; }

        public BattleTestEnemySide(TableEnemyTypeCompositionProvider enemyProvider, IDamageFormula damageFormula, IUnitSpatialQuery spatialQuery)
        {
            this.enemyProvider = enemyProvider;
            this.damageFormula = damageFormula;
            this.spatialQuery = spatialQuery;
        }

        public void SetVisualReader(IUnitVisualReader reader) => art = reader ?? UnitArtSource.None;

        public void BeginBattle(float fieldRadius)
        {
            Morale = new PartyMorale();
            WaveCoordinator = new MoraleWaveCoordinator(fieldRadius);
        }

        public BattleUnitStats GetDefaultStats(BattleTestUnitKind kind) => enemyProvider.GetStatsForType(kind.ToEnemyType());

        public BattleCharacterUnit CreatePreviewUnit(BattleTestRoster.Entry entry)
        {
            var stats = entry.StatsOverride ?? GetDefaultStats(entry.Kind);
            var (controller, facings, projectileArt) = art.Find(ArtKindOf(entry));
            return new BattleCharacterUnit(entry.Position, isAlly: false, stats, damageFormula, new PartyMorale(), new MoraleWaveCoordinator(0f), spatialQuery, 0f, icon: art.ArtPlaceholderOf(UnitKindKey(entry.Kind)),
                animatorController: controller, artFacings: facings, projectileArt: projectileArt);
        }

        public BattleCharacterUnit CreateBattleUnit(BattleTestRoster.Entry entry, BattleTestBattleContext context)
        {
            var stats = entry.StatsOverride ?? GetDefaultStats(entry.Kind);
            var (controller, facings, projectileArt) = art.Find(ArtKindOf(entry));
            return new BattleCharacterUnit(entry.Position, isAlly: false, stats, damageFormula, Morale, WaveCoordinator, spatialQuery, context.FleeTravelDistance, icon: art.ArtPlaceholderOf(UnitKindKey(entry.Kind)),
                animatorController: controller, attackTiming: art.ReadTiming(ArtKindOf(entry), controller), artFacings: facings,
                projectileLauncher: context.ProjectileLauncher, projectileArt: projectileArt);
        }

        // 그림·타격 시점은 항목마다 한 번 뽑은 외형으로 찾는다. 대체 도형은 적 타입(UnitKindKey) 그대로.
        private string ArtKindOf(BattleTestRoster.Entry entry) => entry.ArtKind ??= art.PickArtKind(UnitKindKey(entry.Kind));

        private static string UnitKindKey(BattleTestUnitKind kind) => kind.ToEnemyType();
    }
}
