namespace Game.Core
{
    /// <summary>
    /// 인스펙터에서 드롭다운으로 선택 가능한 콘텐츠 씬 식별자.
    /// </summary>
    public enum ContentSceneId
    {
        Hub,
        Field,
        /// <summary>새 게임 진입 전용(설계 141 §4.1) - 화면 없이 새 게임 처리 후 Hub로 넘어간다.</summary>
        Opening,
    }
}
