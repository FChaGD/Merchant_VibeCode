namespace Game.Core
{
    /// <summary>'이동' 창 아이콘 키(설계 138 §2). 지도 표식과 정보 패널에 같은 그림을 쓴다. 빈칸 = 기본 도시 표식.</summary>
    public static class ScenarioMoveIconKeys
    {
        public const string CurrentLocation = "CurrentLocation";
        public const string Unknown = "Unknown";

        public static bool IsValid(string key) => string.IsNullOrEmpty(key) || key == CurrentLocation || key == Unknown;
    }
}
