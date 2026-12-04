namespace Game.Core
{
    /// <summary>
    /// 해금 판정 모드(설계 137 §6.3). 기본은 전부 해금 - 에디터에서 Hub·Field·배틀 테스트로 바로 Play하는 개발 흐름을 막지 않기 위해서다(결정 1안).
    /// 새 게임(오프닝)과 디버그 "전부 잠금"만 조건 모드로 바꾼다.
    /// </summary>
    public enum UnlockMode
    {
        AllUnlocked,
        Conditional,
    }
}
