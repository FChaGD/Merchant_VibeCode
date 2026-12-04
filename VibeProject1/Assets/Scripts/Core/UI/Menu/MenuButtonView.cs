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
    /// </summary>
    public class MenuButtonView : MonoBehaviour, IManagedComponent, IMenuButtonVisibility
    {
        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup group;

        public event Action Clicked;

        public void RegisterSelf(IDependencyRegistrar registrar) => registrar.Register<IMenuButtonVisibility>(this);
        public void ResolveDependencies(IDependencyResolver registrar) { }

        public void SetVisible(bool visible)
        {
            if (group == null) return; // Play 종료 때 콘텐츠 씬 연출이 나중에 정리되며 부른다
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
        }

        private void OnEnable() => button.onClick.AddListener(RaiseClicked);
        private void OnDisable() => button.onClick.RemoveListener(RaiseClicked);

        private void RaiseClicked() => Clicked?.Invoke();
    }
}
