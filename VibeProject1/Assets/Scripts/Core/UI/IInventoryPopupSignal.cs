using System;

namespace Game.Core
{
    /// <summary>인벤토리 팝업을 여닫는 요청 알림 - 비모달이라 두 축 신호(IUIVisibilitySignal)에는 나오지 않는다. 키로 열 때도 온다.</summary>
    public interface IInventoryPopupSignal
    {
        event Action InventoryPopupToggled;
    }
}
