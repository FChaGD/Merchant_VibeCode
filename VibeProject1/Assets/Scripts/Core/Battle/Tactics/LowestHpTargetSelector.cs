namespace Game.Core
{
    /// <summary>TargetPriority.LowestHp(원거리딜러, 마무리) - 체력이 가장 낮은 적 우선.</summary>
    public class LowestHpTargetSelector : RankedTargetSelector
    {
        protected override float Score(IDamageable candidate) => -candidate.CurrentHp;
    }
}
