namespace Game.Core
{
    /// <summary>캐릭터 사망 가능 여부 읽기(기획 156 §3.4) - 전투는 이것만 본다.</summary>
    public interface ICharacterMortalityReader
    {
        /// <summary>false면 전투에서 HP 1 아래로 내려가지 않고 강제 도주한다. 모르는 캐릭터는 true(일반 캐릭터와 같음).</summary>
        bool CanDie(string characterId);
    }

    /// <summary>대본이 진행 중에 바꾸는 쓰기 계약.</summary>
    public interface ICharacterMortality : ICharacterMortalityReader
    {
        void SetCanDie(string characterId, bool canDie);
    }

    /// <summary>사망 가능 여부가 필요한 IBattleResultRule 구현체만 구현하는 마커 - IRequiresCaravanAssetDurability와 같은 패턴(OCP).</summary>
    public interface IRequiresCharacterMortality
    {
        void SetCharacterMortalityReader(ICharacterMortalityReader reader);
    }
}
