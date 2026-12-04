namespace Game.Core
{
    /// <summary>게임 입력 액션 전체를 잠시 끈다(메뉴가 열린 동안, 설계 143 §5.2). UI 클릭은 별도 입력이라 계속 동작한다.</summary>
    public interface IInputSuspender
    {
        void SetSuspended(bool suspended);
    }
}
