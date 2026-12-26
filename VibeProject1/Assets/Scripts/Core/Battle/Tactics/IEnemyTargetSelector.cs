namespace Game.Core
{
    /// <summary>
    /// 공격할 적을 고르는 기준(기획 12 §3.1). 대상을 유지할지 판단하려면 "누가 가장 나은가"뿐 아니라 "둘이 동급인가"도 알아야 해서 ITargetSelector와
    /// 나눴다 - 회복 대상 기준은 동급 판정이 필요 없다.
    /// </summary>
    public interface IEnemyTargetSelector : ITargetSelector
    {
        /// <summary>candidate가 current와 동급이거나 더 우선인지. current가 사거리 밖이고 candidate가 사거리 안일 때만 부른다(설계 163 §5.4).</summary>
        bool IsAtLeastAsGood(IDamageable candidate, IDamageable current);
    }
}
