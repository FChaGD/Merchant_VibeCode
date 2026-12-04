using System;

namespace Game.Core
{
    /// <summary>
    /// 새 게임 초기화(설계 141 §4.2) - Bootstrap 상주 저장소가 각자 구현한다. DI는 타입당 1개라 목록 등록이 안 되므로 시작 처리가 Bootstrap 계층에서 구현체를 모은다.
    /// 순서가 작은 것부터 부른다 - 무역품(0)을 비운 뒤 로스터를 비워야 마차 섹션이 사라질 때 물품이 임시 보관으로 옮겨지는 경고가 나지 않는다.
    /// </summary>
    public interface INewGameReset
    {
        int NewGameResetOrder { get; }
        void ResetForNewGame();
    }

    /// <summary>새 게임 상태 - 오프닝 대기(설계 141 §5.1). Hub 로드 때 대기 중이면 오프닝을 시작하고 끝나면 지운다.</summary>
    public interface INewGameState
    {
        bool OpeningPending { get; }
        void ClearOpening();
    }

    public interface INewGameStarter
    {
        void StartNewGame();
    }

    public sealed class NewGameState : INewGameState
    {
        public bool OpeningPending { get; private set; }
        public void MarkOpeningPending() => OpeningPending = true;
        public void ClearOpening() => OpeningPending = false;
    }

    /// <summary>새 게임 초기화 순서 값.</summary>
    public static class NewGameResetOrders
    {
        public const int TradeGoods = 0;
        public const int Default = 10;
    }
}
