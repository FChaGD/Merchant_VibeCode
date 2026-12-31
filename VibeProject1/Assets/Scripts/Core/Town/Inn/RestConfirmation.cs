namespace Game.Core
{
    /// <summary>
    /// 휴식 결과 "확인" 뒤의 갈림길(설계 178 §3) - 휴식 뒤 이벤트가 있으면 최상위 마을 화면으로, 없으면 숙소로. 화면 없이 규칙을 검증하려고 패널에서 뗐다.
    /// </summary>
    public static class RestConfirmation
    {
        /// <summary>이벤트가 맡았으면 true. false면 부른 쪽이 숙소로 돌아간다. 하루도 성립하지 않은 휴식은 쉰 것이 아니라 묻지 않는다. 두 의존성은 선택적이다.</summary>
        public static bool TryRunEvent(int settledDays, ITownEventRunner townEvents, IRootNavigator rootNavigator)
            => settledDays > 0 && townEvents != null && rootNavigator != null && townEvents.TryRunAfterRest(rootNavigator.CloseToRoot);
    }
}
