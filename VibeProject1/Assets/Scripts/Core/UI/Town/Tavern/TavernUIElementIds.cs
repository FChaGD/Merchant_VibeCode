namespace Game.Core
{
    /// <summary>주점 화면(설계 177 §6)의 UIElementMarker.Id. 화면마다 하위 요소를 직렬화 참조로 들어 마커는 화면 단위로만 있다.</summary>
    public static class TavernUIElementIds
    {
        public const string Root = "Tavern.Root";
        public const string Probe = "Tavern.Probe";
        public const string Offer = "Tavern.Offer";
        public const string Notices = "Tavern.Notices";
    }
}
