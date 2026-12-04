using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 새 게임 시작·오프닝 대기를 Bootstrap 수명에 붙인다(설계 141 §4.2). 초기화 대상은 시작할 때 Bootstrap 계층(이 오브젝트의 루트 아래)에서
    /// INewGameReset 구현을 모은다 - DI가 타입당 1개라 목록을 등록할 수 없고, 새 게임은 한 번뿐이라 탐색 비용은 문제가 아니다.
    /// </summary>
    public class NewGameManager : MonoBehaviour, INewGameStarter, IManagedComponent
    {
        private readonly NewGameState state = new();
        private NewGameStarter starter;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<INewGameState>(state);
            registrar.Register<INewGameStarter>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            registrar.TryResolve(out IUnlockControl unlock);
            registrar.TryResolve(out ITripCurrentLocationRepository location);
            registrar.TryResolve(out IScenarioMoveTableReader moves);
            starter = new NewGameStarter(CollectResets, unlock, location, moves, state, message => Debug.LogWarning(message));
        }

        public void StartNewGame() => starter.StartNewGame();

        private IEnumerable<INewGameReset> CollectResets() => transform.root.GetComponentsInChildren<INewGameReset>(true);
    }
}
