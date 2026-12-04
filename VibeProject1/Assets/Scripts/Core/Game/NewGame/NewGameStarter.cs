using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core
{
    /// <summary>
    /// 새 게임 시작 처리(설계 141 §4.2) - 저장소 초기화 → 해금 조건 모드 → 현재 위치 = 시나리오 이동 1의 출발 도시 → 오프닝 대기.
    /// 초기화 목록은 호출 때 받는다 - 시작 처리 생성 시점(DI 해결)에는 다른 저장소가 아직 해결 전일 수 있다.
    /// </summary>
    public sealed class NewGameStarter : INewGameStarter
    {
        public const int FirstScenarioMoveId = 1;

        private readonly Func<IEnumerable<INewGameReset>> resets;
        private readonly IUnlockControl unlock;
        private readonly ITripCurrentLocationRepository location;
        private readonly IScenarioMoveTableReader moves;
        private readonly NewGameState state;
        private readonly Action<string> warn;

        public NewGameStarter(Func<IEnumerable<INewGameReset>> resets, IUnlockControl unlock, ITripCurrentLocationRepository location,
            IScenarioMoveTableReader moves, NewGameState state, Action<string> warn)
        {
            this.resets = resets;
            this.unlock = unlock;
            this.location = location;
            this.moves = moves;
            this.state = state;
            this.warn = warn ?? (_ => { });
        }

        public void StartNewGame()
        {
            foreach (var reset in (resets?.Invoke() ?? Enumerable.Empty<INewGameReset>()).OrderBy(r => r.NewGameResetOrder)) reset.ResetForNewGame();

            // 이력을 지운 뒤에 판정한다 - 해금은 일방향이라 먼저 판정하면 이전 게임의 해금이 남는다.
            if (unlock != null)
            {
                unlock.SetMode(UnlockMode.Conditional);
                unlock.ResetToConditions();
            }
            else warn("새 게임: 해금 관리가 없다 - 해금 모드를 바꾸지 않는다.");

            if (moves != null && moves.TryGet(FirstScenarioMoveId, out var row)) location?.SetCurrentCity(row.FromCityId);
            else warn($"새 게임: 시나리오 이동 {FirstScenarioMoveId}이 없어 현재 위치를 바꾸지 않는다(Tools > Game > Table > Import Scenario Move).");

            state.MarkOpeningPending();
        }
    }
}
