#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Core.DebugTools
{
    /// <summary>
    /// 디버깅 전용 - Hub에서 시나리오 이동 1번을 대기시키거나 해제한다(설계 138 §5). 오프닝(설계 141)이 생기기 전까지 '이동' 버튼·창을 확인하는 수단이다.
    /// 상행 디버그 창(TripDebugView)은 Field에서만 그려 Hub용으로 따로 둔다. 자리는 왼쪽 아래, 내구도 디버그 버튼 바로 위 줄.
    /// ScenarioMoveManager와 같은 GameObject(Bootstrap 상주)에 붙고 ScenarioMoveDebugInstaller가 설치/제거한다.
    /// 걷어낼 때는 Remove 메뉴 → 이 파일·설치기 삭제 → DebugToolsBulkInstaller 두 줄 삭제.
    /// </summary>
    public class ScenarioMoveDebugView : MonoBehaviour
    {
        private const int DebugMoveId = 1;
        private const float Width = 160f;
        private const float Height = 26f;
        private const float Margin = 8f;
        private const float RowGap = 4f;

        private IScenarioMovePending pending;
        private bool isHubLoaded;

        private void Start()
        {
            var dependencies = FindFirstObjectByType<DependencyManager>();
            if (dependencies != null) dependencies.TryResolve(out pending);
        }

        private void OnEnable()
        {
            isHubLoaded = SceneManager.GetSceneByName(SceneNames.Hub).isLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == SceneNames.Hub) isHubLoaded = true;
        }

        private void HandleSceneUnloaded(Scene scene)
        {
            if (scene.name == SceneNames.Hub) isHubLoaded = false;
        }

        private void OnGUI()
        {
            if (GameTime.IsPaused) return; // OnGUI는 메뉴 화면 위에 그려진다
            if (!isHubLoaded || pending == null) return;
            var rect = new Rect(Margin, Screen.height - Margin - (Height + RowGap) * 2f + RowGap, Width, Height);
            if (pending.HasPending)
            {
                if (GUI.Button(rect, $"시나리오 이동 대기 해제({pending.PendingId})")) pending.Clear();
            }
            else if (GUI.Button(rect, $"시나리오 이동 대기({DebugMoveId})")) pending.Set(DebugMoveId);
        }
    }
}
#endif
