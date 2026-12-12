using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>계속할 수 없는 오류의 내용(설계 149 §3.6). 코드는 어디서 났는지, 원인은 왜 났는지를 사람이 읽을 수 있게 적는다.</summary>
    public readonly struct FatalError
    {
        public string Code { get; }
        public string Summary { get; }
        public string Cause { get; }

        public FatalError(string code, string summary, string cause)
        {
            Code = code;
            Summary = summary;
            Cause = cause;
        }
    }

    public interface IFatalErrorReporter
    {
        /// <summary>오류 화면을 띄운다 - 플레이어가 "종료"를 누르면 게임이 끝난다. 이미 떠 있으면 처음 것을 유지한다(뒤의 것은 대개 여파다).</summary>
        void Report(FatalError error);
    }

    /// <summary>
    /// 계속할 수 없는 오류 화면(설계 149 §3.6, 사용자 결정 2026-12-12). 대본이 끊긴 채 진행하면 해금·강제 휴식이 어긋나 원인을 알 수 없는 상태로 남으므로, 코드와 원인을 보이고 끝낸다.
    /// Bootstrap 상주 캔버스 맨 위라 어느 씬·연출 중에도 보인다.
    /// </summary>
    public class FatalErrorView : MonoBehaviour, IManagedComponent, IFatalErrorReporter
    {
        // 예외 문구가 길면 글자가 읽을 수 없이 작아진다 - 전체 내용은 로그에 남는다.
        private const int MaxCauseLength = 600;

        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text codeText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button quitButton;

        private IInputSuspender input;

        public void RegisterSelf(IDependencyRegistrar registrar) => registrar.Register<IFatalErrorReporter>(this);
        public void ResolveDependencies(IDependencyResolver registrar) => registrar.TryResolve(out input);

        public void Report(FatalError error)
        {
            Debug.LogError($"[{error.Code}] {error.Summary}\n{error.Cause}");
            if (root.activeSelf) return;
            codeText.text = $"오류 코드: {error.Code}";
            messageText.text = $"{error.Summary}\n\n원인: {Shorten(error.Cause)}";
            root.SetActive(true);
            input?.SetSuspended(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);   // 뒤 화면의 선택된 버튼이 Enter로 눌리지 않게
        }

        private static string Shorten(string text) => text != null && text.Length > MaxCauseLength ? text.Substring(0, MaxCauseLength) + "…" : text;

        private void OnEnable() => quitButton.onClick.AddListener(Quit);
        private void OnDisable() => quitButton.onClick.RemoveListener(Quit);

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
