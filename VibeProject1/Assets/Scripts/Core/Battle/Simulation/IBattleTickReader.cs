namespace Game.Core
{
    /// <summary>전투 화면이 틱 사이를 보간할 때 읽는 값(설계 162 §4) - 화면이 틱을 진행시키지 못하게 읽기만 나눴다.</summary>
    public interface IBattleTickReader
    {
        /// <summary>직전 틱(0)과 현재 틱(1) 사이에서 지금 그릴 위치.</summary>
        float Alpha { get; }

        /// <summary>지금까지 돈 틱 수 - 실행 중인 틱도 포함한다.</summary>
        int TickCount { get; }
    }
}
