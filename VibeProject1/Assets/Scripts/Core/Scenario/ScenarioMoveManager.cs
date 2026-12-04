using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 시나리오 이동 Bootstrap 상주(설계 138 §4.1) - 테이블 조회·대기 상태 등록과 대본 명령 `scenario_move` 등록만 한다. 대기가 씬 전환을 넘어 유지돼야 해서
    /// (오프닝 대본이 Hub에서 대기시키고, 출발 버튼은 그 뒤에 읽는다) 상주 컴포넌트에 둔다.
    /// </summary>
    public class ScenarioMoveManager : MonoBehaviour, IScenarioMoveTableReader, INewGameReset, IManagedComponent
    {
        [SerializeField] private ScenarioMoveTableAsset table;

        private ScenarioMovePendingState pending;
        private IDialogueCommandRegistry registeredOn;

        private void Awake() => EnsurePending();

        private ScenarioMovePendingState EnsurePending() => pending ??= new ScenarioMovePendingState(id => TryGet(id, out _), message => Debug.LogWarning(message));

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IScenarioMovePending>(EnsurePending());
            registrar.Register<IScenarioMoveTableReader>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            if (table == null) Debug.LogWarning($"{nameof(ScenarioMoveManager)}: 시나리오 이동 테이블이 없다(Tools > Game > Table > Import Scenario Move → Build Bootstrap Scene).");
            if (!registrar.TryResolve(out IDialogueCommandRegistry commands))
            {
                Debug.LogWarning($"{nameof(ScenarioMoveManager)}: 대사 실행기가 없어 `{ScenarioMoveCommands.Name}` 명령을 등록하지 않는다(Tools > Game > Build Bootstrap Scene).");
                return;
            }
            if (commands == registeredOn) return; // 같은 실행기에 같은 이름을 다시 등록하면 Yarn 오류
            commands.AddCommand(ScenarioMoveCommands.Name, (Action<int>)(id => EnsurePending().Set(id)));
            registeredOn = commands;
        }

        public int NewGameResetOrder => NewGameResetOrders.Default;
        public void ResetForNewGame() => EnsurePending().Clear();

        public bool TryGet(int id, out ScenarioMoveRow row)
        {
            row = null;
            return table != null && table.TryGet(id, out row);
        }
    }
}
