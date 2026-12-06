namespace Game.Core
{
    /// <summary>
    /// 씬 전환 진행 판정(설계 143 §5.4). 진행 중 = 커튼이 덮음 · 커튼 페이드 중 · 마지막으로 시작한 로드가 드러나기 전 중 하나.
    /// 연출 컨트롤러에서 떼어 둔 이유: 로딩 절차는 새 로드가 시작되면 이전 로드의 마무리를 취소해 그 드러남이 오지 않는다(Opening→Hub).
    /// 로드를 개수로 세면 1이 남아 영구히 진행 중이 됐다 - 이런 순서 경우를 테스트로 묶어 두려고 순수 클래스로 뺐다.
    /// 로드는 마지막 하나의 씬 이름만 기억한다. 늦게 온 이전 로드의 드러남은 무시한다.
    /// </summary>
    public sealed class SceneTransitionActivityState
    {
        private bool isFading;
        private string pendingLoadScene;

        /// <summary>커튼이 화면을 덮고 있다(슬라이드 시작·최초 로드 ~ 드러남). 연출 중복 트리거 방지에도 쓴다.</summary>
        public bool IsCovering { get; private set; }

        public bool IsActive => IsCovering || isFading || pendingLoadScene != null;

        public void Cover() => IsCovering = true;

        /// <summary>드러남 - 덮개를 내리고 페이드를 시작한다.</summary>
        public void StartFade()
        {
            IsCovering = false;
            isFading = true;
        }

        public void EndFade() => isFading = false;

        public void LoadStarted(string sceneName) => pendingLoadScene = sceneName;

        public void LoadCompleted(string sceneName)
        {
            if (pendingLoadScene == sceneName) pendingLoadScene = null;
        }
    }
}
