#if UNITY_EDITOR
namespace Game.Core.DebugTools
{
    /// <summary>
    /// 디버깅 전용 - 이력·대화·이벤트 디버그(EncounterDebugView·DialogueDebugView·EventDebugView)는 오른쪽 위 같은 자리에 창을 펼친다. 하나를 펼치면 나머지를 접는다 -
    /// 겹쳐 그려지지 않게. 디버그 도구를 걷어낼 때 세 뷰와 함께 지운다.
    /// </summary>
    public static class NarrativeDebugPanels
    {
        public const string History = "history";
        public const string Dialogue = "dialogue";
        public const string Event = "event";

        /// <summary>오른쪽 여백 - 메뉴 버튼(설계 142, 오른쪽 끝 48px)을 가리지 않게 그 왼쪽에 둔다.</summary>
        public const float MarginRight = 56f;

        public static string Expanded { get; set; }

        public static void Toggle(string panel) => Expanded = Expanded == panel ? null : panel;
    }
}
#endif
