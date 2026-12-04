using System.Collections;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Opening 씬 배선(설계 141 §4.1) - 로드되면 새 게임을 시작하고 Hub로 넘어간다. Opening에는 화면이 없어 슬라이드 연출(콘텐츠 루트) 없이 씬 로더로 바로 전환한다.
    /// 한 프레임 미룬다 - 같은 로드 완료 알림을 받는 로딩 절차가 Opening 로드를 마무리한 뒤 다음 전환을 시작하게.
    /// </summary>
    public class OpeningSceneWiring : MonoBehaviour, IContentSceneUIWiring
    {
        public ContentSceneId SceneId => ContentSceneId.Opening;

        public void Wire(IDependencyResolver registrar, IUIManager uiManager, IPanelRegistrar panelRegistrar, IInventoryPopupRegistrar inventoryRegistrar)
        {
            if (registrar.TryResolve(out INewGameStarter starter)) starter.StartNewGame();
            else Debug.LogWarning("새 게임 시작 처리가 없다 - 새 게임 없이 Hub로 간다(Tools > Game > Build Bootstrap Scene).");

            if (!registrar.TryResolve(out ISceneLoader loader))
            {
                Debug.LogWarning("씬 로더가 없어 Hub로 넘어갈 수 없다.");
                return;
            }
            StartCoroutine(TransitionNextFrame(loader));
        }

        private static IEnumerator TransitionNextFrame(ISceneLoader loader)
        {
            yield return null;
            loader.Transition(SceneNames.Hub);
        }
    }
}
