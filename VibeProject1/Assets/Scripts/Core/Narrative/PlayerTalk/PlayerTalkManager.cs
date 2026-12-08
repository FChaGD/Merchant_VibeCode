using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 플레이어 대화 상태 Bootstrap 상주(설계 145 §3) - 상태(PlayerTalkState) DI 등록, 새 게임 초기화, 대본 명령 등록만 한다. 키워드·확정 대화·동행은 씬 전환을 넘어
    /// 유지돼야 해서 상주 컴포넌트에 둔다. 명령은 효과 명령 허브가 아니라 여기서 등록한다 - 효과 명령은 이벤트 진행 중에만 동작해 대화 대본에서 쓸 수 없다.
    /// 저장/불러오기 전이라 Play 세션 동안만 유지한다(이력 저장소와 같음).
    /// </summary>
    public class PlayerTalkManager : MonoBehaviour, INewGameReset, IManagedComponent
    {
        private readonly PlayerTalkState state = new();
        private IKeywordCatalogReader keywords;
        private IEncounterContentReader content;
        private ICharacterCatalogReader characters;
        private IAcquisitionNoticeSink notices;
        private IDialogueCommandRegistry registeredOn;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IPlayerTalkStateReader>(state);
            registrar.Register<IPlayerTalkStateWriter>(state);
            registrar.Register<IPlayerTalkStateChangeSignal>(state);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            registrar.TryResolve(out keywords);
            registrar.TryResolve(out content);
            registrar.TryResolve(out notices);
            registrar.TryResolve(out characters);
            if (!registrar.TryResolve(out IDialogueCommandRegistry commands))
            {
                Debug.LogWarning($"{nameof(PlayerTalkManager)}: 대사 실행기가 없어 플레이어 대화 명령을 등록하지 않는다(Tools > Game > Build Bootstrap Scene).");
                return;
            }
            if (commands == registeredOn) return; // 같은 실행기에 같은 이름을 다시 등록하면 Yarn 오류
            PlayerTalkCommands.Create(() => state, () => keywords, () => content, () => characters, () => notices, message => Debug.LogWarning(message)).Register(commands);
            registeredOn = commands;
        }

        public int NewGameResetOrder => NewGameResetOrders.Default;
        public void ResetForNewGame() => state.Clear();
    }
}
