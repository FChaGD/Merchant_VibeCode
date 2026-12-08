namespace Game.Core
{
    /// <summary>
    /// Field 획득 안내 패널의 아래 경계(화면 높이 비율). 인스톨러가 패널을 놓고, 좌상단 상행 디버그 줄(TripDebugView)이 이 아래로 비켜 그린다 -
    /// 게임 UI 자리를 먼저 정하고 디버그를 맞추는 규칙(UI 배치 겹침 점검)이라 값 하나를 공유한다.
    /// </summary>
    public static class FieldNoticeLayout
    {
        public const float BottomRatio = 0.72f;
    }
}
