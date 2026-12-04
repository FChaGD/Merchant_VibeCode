using System;

namespace Game.Core
{
    /// <summary>
    /// 이력(플래그·완료 기록)이 바뀌었다는 알림(설계 137 §6.4) - 해금 재판정 계기. 읽기 계약(IEncounterHistoryReader)에 넣지 않고 따로 둔 것은
    /// 그 계약의 구현체·테스트 대역이 전부 바뀌는 것을 피하기 위해서다. 별도 타입으로 등록한다.
    /// </summary>
    public interface IEncounterHistoryChangeSignal
    {
        event Action Changed;
    }
}
