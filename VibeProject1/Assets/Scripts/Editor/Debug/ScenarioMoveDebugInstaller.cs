using Game.Core.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Core.Editor.DebugTools
{
    /// <summary>
    /// 시나리오 이동 대기 디버그 버튼(ScenarioMoveDebugView)을 ScenarioMoveManager와 같은 GameObject에 설치/제거한다(설계 138 §5). Bootstrap.unity를 열고 실행해야 한다.
    /// 걷어낼 때는 Remove 메뉴를 먼저 실행한 뒤 이 파일과 ScenarioMoveDebugView.cs(+.meta)를 지우고 DebugToolsBulkInstaller의 두 줄을 지운다.
    /// </summary>
    public static class ScenarioMoveDebugInstaller
    {
        [MenuItem("Tools/Game/Debug/Install/Scenario Move Debug")]
        public static void Install()
        {
            var manager = Object.FindFirstObjectByType<ScenarioMoveManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                Debug.LogWarning("씬에서 ScenarioMoveManager를 찾을 수 없다 - Bootstrap.unity를 열고 Build Bootstrap Scene을 먼저 실행하라.");
                return;
            }

            if (manager.gameObject.GetComponent<ScenarioMoveDebugView>() == null) Undo.AddComponent<ScenarioMoveDebugView>(manager.gameObject);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            Debug.Log("시나리오 이동 디버그 버튼 설치 완료. Ctrl+S로 씬을 저장하라.");
        }

        [MenuItem("Tools/Game/Debug/Remove/Scenario Move Debug")]
        public static void Remove()
        {
            var manager = Object.FindFirstObjectByType<ScenarioMoveManager>(FindObjectsInactive.Include);
            if (manager == null) return;

            var component = manager.gameObject.GetComponent<ScenarioMoveDebugView>();
            if (component != null) Undo.DestroyObjectImmediate(component);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            Debug.Log("시나리오 이동 디버그 버튼 제거 완료. Ctrl+S로 씬을 저장하라.");
        }
    }
}
