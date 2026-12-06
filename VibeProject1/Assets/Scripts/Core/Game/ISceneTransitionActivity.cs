using System;

namespace Game.Core
{
    /// <summary>
    /// 씬 전환 연출이 진행 중인지(슬라이드 시작 ~ 드러남 신호). Bootstrap 메뉴 버튼이 전환 중에 눌리지 않게 하려고 둔다(보이기는 한다) -
    /// 커튼(정렬 100)이 버튼(정렬 50)을 덮지만, Field→Hub 슬라이드는 커튼이 왼쪽에서 들어와 우측 상단 버튼이 잠시 드러난다.
    /// 그때 메뉴를 열면 게임 정지로 전환이 반쯤 진행된 채 멈춘다. ISceneRevealSignal은 끝 시점만 알리므로 따로 나눴다(ISP).
    /// </summary>
    public interface ISceneTransitionActivity
    {
        bool IsTransitionActive { get; }
        event Action<bool> TransitionActiveChanged;
    }
}
