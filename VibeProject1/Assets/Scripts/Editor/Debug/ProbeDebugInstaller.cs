using Game.Core.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Core.Editor.DebugTools
{
    /// <summary>
    /// 정탐 디버그 창(ProbeDebugView)을 ProbeCoordinator와 같은 GameObject에 설치/제거한다(설계 177 §9). Bootstrap.unity를 열고 실행해야 한다.
    /// 걷어낼 때는 Remove 메뉴를 먼저 실행한 뒤 이 파일과 ProbeDebugView.cs(+.meta)를 지우고 DebugToolsBulkInstaller의 두 줄을 지운다.
    /// </summary>
    public static class ProbeDebugInstaller
    {
        [MenuItem("Tools/Game/Debug/Install/Probe Debug")]
        public static void Install()
        {
            var coordinator = Object.FindFirstObjectByType<ProbeCoordinator>(FindObjectsInactive.Include);
            if (coordinator == null)
            {
                Debug.LogWarning("씬에서 ProbeCoordinator를 찾을 수 없다 - Bootstrap.unity를 열고 Build Bootstrap Scene을 먼저 실행하라.");
                return;
            }

            if (coordinator.gameObject.GetComponent<ProbeDebugView>() == null) Undo.AddComponent<ProbeDebugView>(coordinator.gameObject);
            EditorSceneManager.MarkSceneDirty(coordinator.gameObject.scene);
            Debug.Log("정탐 디버그 창 설치 완료. Ctrl+S로 씬을 저장하라.");
        }

        [MenuItem("Tools/Game/Debug/Remove/Probe Debug")]
        public static void Remove()
        {
            var coordinator = Object.FindFirstObjectByType<ProbeCoordinator>(FindObjectsInactive.Include);
            if (coordinator == null) return;

            var component = coordinator.gameObject.GetComponent<ProbeDebugView>();
            if (component != null) Undo.DestroyObjectImmediate(component);
            EditorSceneManager.MarkSceneDirty(coordinator.gameObject.scene);
            Debug.Log("정탐 디버그 창 제거 완료. Ctrl+S로 씬을 저장하라.");
        }
    }
}
