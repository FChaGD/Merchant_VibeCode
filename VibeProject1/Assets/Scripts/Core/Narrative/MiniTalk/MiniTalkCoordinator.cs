using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>미니 대사창이 뜰 수 있는 시점을 알리는 창구 - 알리는 쪽은 뜰 대사가 있는지 모른다.</summary>
    public interface IMiniTalkTrigger
    {
        void Raise(string moment);
        /// <summary>빈 곳 클릭을 다른 대사가 쓰는 동안(정탐) 창 자체를 눌렀을 때만 넘긴다.</summary>
        void SetAdvanceOnlyOnWindow(bool only);
    }

    public interface IMiniTalkViewBinder
    {
        void BindView(MiniTalkView view);
    }

    /// <summary>
    /// 미니 대사창 규칙(MiniTalkSession)을 Bootstrap 수명에 붙인다(설계 176 §4) - 의존성 조회, 프레임 진행, 닫는 신호 구독만 맡는다.
    /// 누르기는 화면을 덮는 영역 대신 입력 액션으로 받는다 - 떠 있는 동안에도 아래 화면을 그대로 조작할 수 있어야 한다(기획 174 §3.3).
    /// </summary>
    public class MiniTalkCoordinator : MonoBehaviour, IMiniTalkTrigger, IMiniTalkViewBinder, IManagedComponent
    {
        private readonly List<RaycastResult> hits = new();
        private MiniTalkSession session;
        private MiniTalkView view;
        private IUIHideCondition townEventRunning;
        private Action unsubscribe;
        private IInputManager input;
        private IDisposable pressSubscription;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IMiniTalkTrigger>(this);
            registrar.Register<IMiniTalkViewBinder>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            Unsubscribe();
            session = null;
            registrar.TryResolve(out IMiniTalkContentReader talks);
            registrar.TryResolve(out IEncounterHistoryReader history);
            registrar.TryResolve(out IEncounterHistoryWriter historyWriter);
            if (talks == null || history == null || historyWriter == null)
            {
                Debug.LogWarning($"{nameof(MiniTalkCoordinator)}: 콘텐츠나 이력 저장소가 없어 미니 대사창이 뜨지 않는다(Tools > Game > Build Bootstrap Scene).");
                return;
            }
            registrar.TryResolve(out ICharacterCatalogReader catalog);
            registrar.TryResolve(out IEncounterContentReader content);
            var speakers = new SpeakerDirectory(catalog, content);
            session = new MiniTalkSession(new MiniTalkSources
            {
                Talks = () => talks.MiniTalks,
                History = history,
                HistoryWriter = historyWriter,
                Context = new RestEncounterContextSource(registrar).Build,   // 마을에 머무는 동안의 문맥은 휴식과 같다
                Speakers = new SpeakerPresentation(speakers.NameOf, speakers.PortraitKeyOf),
            });
            session.BindView(view);
            registrar.TryResolve(out input);
            Subscribe(registrar);
        }

        public void Raise(string moment) => session?.Raise(moment);

        public void SetAdvanceOnlyOnWindow(bool only)
        {
            if (session != null) session.AdvanceOnlyOnWindow = only;
        }

        public void BindView(MiniTalkView newView)
        {
            view = newView;
            session?.BindView(newView);
            // 입력 관리자는 의존성 조회 시점에 아직 준비되지 않았을 수 있어(Awake 순서) 화면이 연결될 때 구독한다.
            pressSubscription?.Dispose();
            pressSubscription = newView != null ? input?.Subscribe(GameInputActionIds.PointerPress, HandlePress) : null;
        }

        private void Update() => session?.Tick(GameTime.UnscaledDelta, townEventRunning != null && townEventRunning.IsActive);

        private void Subscribe(IDependencyResolver registrar)
        {
            void OnScreenChanged(bool _) => session.Dismiss();
            void OnPopupToggled() => session.Dismiss();
            void OnTownEventChanged()
            {
                if (townEventRunning.IsActive) session.Dismiss();
            }

            if (registrar.TryResolve(out IUIVisibilitySignal visibility))
            {
                visibility.RootDepthChanged += OnScreenChanged;
                visibility.ScreenOpenChanged += OnScreenChanged;
                visibility.ModalPopupOpenChanged += OnScreenChanged;
                unsubscribe += () =>
                {
                    visibility.RootDepthChanged -= OnScreenChanged;
                    visibility.ScreenOpenChanged -= OnScreenChanged;
                    visibility.ModalPopupOpenChanged -= OnScreenChanged;
                };
            }
            if (registrar.TryResolve(out IMenuOpenSignal menu))
            {
                menu.MenuOpenChanged += OnScreenChanged;
                unsubscribe += () => menu.MenuOpenChanged -= OnScreenChanged;
            }
            if (registrar.TryResolve(out IInventoryPopupSignal popups))
            {
                popups.InventoryPopupToggled += OnPopupToggled;
                unsubscribe += () => popups.InventoryPopupToggled -= OnPopupToggled;
            }
            if (registrar.TryResolve(out ITownEventRunner townEvents))
            {
                var condition = townEventRunning = townEvents.RunningCondition;
                condition.Changed += OnTownEventChanged;
                unsubscribe += () => condition.Changed -= OnTownEventChanged;
            }
        }

        private void HandlePress()
        {
            if (session == null || !session.IsShowing || Pointer.current == null || EventSystem.current == null) return;
            hits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Pointer.current.position.ReadValue() }, hits);
            var top = hits.Count > 0 ? hits[0].gameObject.transform : null;
            var pressed = top != null ? top.GetComponentInParent<Selectable>() : null;
            session.Press(pressed != null && pressed.IsInteractable(), top != null && top.IsChildOf(view.transform));
        }

        private void Unsubscribe()
        {
            unsubscribe?.Invoke();
            unsubscribe = null;
            townEventRunning = null;
        }

        private void OnDestroy()
        {
            Unsubscribe();
            pressSubscription?.Dispose();
        }
    }
}
