namespace Game.Core
{
    public interface IPlayerCurrencyHudController
    {
        /// <param name="roster">보유 현황(마차·용병/시설 수) 출처. 없으면 수 칸에 "-"를 표시한다(설계 101번 §4.3).</param>
        /// <param name="reputation">평판 칸(설계 107번 §10) - 없으면 칸을 숨긴다.</param>
        /// <param name="unlocks">디냘 칸 해금 강조와 변환 창 잠금(설계 149 §5.1) - 없으면 강조 없이 항상 열린다.</param>
        void RegisterCurrencyUI(SceneUIRoot sceneUIRoot, IGoldHoldingsReader goldHoldings, IPanelNavigator uiManager, ICaravanRosterProvider roster, IReputationReader reputation = null, IUnlockReader unlocks = null);
    }
}
