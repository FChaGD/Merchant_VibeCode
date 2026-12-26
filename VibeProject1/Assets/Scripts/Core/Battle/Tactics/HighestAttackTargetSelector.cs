namespace Game.Core
{
    /// <summary>TargetPriority.HighestAttack(원거리딜러, 저격) - 공격력이 가장 높은 적 우선.</summary>
    public class HighestAttackTargetSelector : RankedTargetSelector
    {
        protected override float Score(IDamageable candidate) => candidate.Attack;
    }
}
