using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>메뉴 버튼 숨김(기획 135 4행 "UI 없음") - 콘텐츠 씬의 연출이 Bootstrap 버튼을 잠시 가린다.</summary>
    public interface IMenuButtonVisibility
    {
        void SetVisible(bool visible);
    }

    /// <summary>
    /// 우측 상단 메뉴 버튼(설계 142). Bootstrap 캔버스에 있어 콘텐츠 씬의 해금 숨김·이벤트 가림이 닿지 않는다. 누르면 MenuPanel이 메뉴 화면을 연다(설계 143).
    /// 콘텐츠 연출(오프닝·인물 등장)의 숨김과 씬 전환 중 누름 차단을 따로 들고 합친다. 하나만 들면 전환이 끝날 때
    /// 연출이 숨겨 둔 버튼을 눌리게 되살리거나 그 반대가 된다. 전환 중엔 보이게 두되 누를 수 없게 한다 - 메뉴가 열리면 게임 정지로 전환이 반쯤 진행된 채 멈춘다.
    /// </summary>
    public class MenuButtonView : MonoBehaviour, IManagedComponent, IMenuButtonVisibility
    {
        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup group;

        private ISceneTransitionActivity transition; // 선택적 - 없으면 전환 중 차단 없이 기존 동작
        private bool contentVisible = true;
        private bool transitionActive;

        public event Action Clicked;

        public void RegisterSelf(IDependencyRegistrar registrar) => registrar.Register<IMenuButtonVisibility>(this);

        // 전환 컨트롤러가 이보다 먼저 해결되며 최초 로드 커튼을 띄웠을 수 있다 - 구독 후 현재 값을 한 번 읽는다.
        public void ResolveDependencies(IDependencyResolver registrar)
        {
            if (!registrar.TryResolve(out transition)) return;
            transition.TransitionActiveChanged += HandleTransitionActiveChanged;
            HandleTransitionActiveChanged(transition.IsTransitionActive);
        }

        public void SetVisible(bool visible)
        {
            contentVisible = visible;
            Apply();
        }

        private void HandleTransitionActiveChanged(bool active)
        {
            transitionActive = active;
            Apply();
        }

        private void Apply()
        {
            if (group == null) return; // Play 종료 때 콘텐츠 씬 연출이 나중에 정리되며 부른다
            group.alpha = contentVisible ? 1f : 0f;
            group.blocksRaycasts = contentVisible;
            // 전환 중엔 보이되 눌리지 않게 - 클릭만 막으면 방향키로 선택이 옮겨 와 Enter/Space로 눌린다. 비활성 색으로 흐려진다.
            // 숨김 중에도 같은 이유로 비활성이다.
            group.interactable = contentVisible && !transitionActive;
        }

        private void OnEnable() => button.onClick.AddListener(RaiseClicked);
        private void OnDisable() => button.onClick.RemoveListener(RaiseClicked);

        private void RaiseClicked() => Clicked?.Invoke();

        private void OnDestroy()
        {
            if (transition != null) transition.TransitionActiveChanged -= HandleTransitionActiveChanged;
        }
    }
}
