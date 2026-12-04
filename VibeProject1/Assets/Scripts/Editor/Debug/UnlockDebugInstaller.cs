using Game.Core.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Core.Editor.DebugTools
{
    /// <summary>
    /// 기능 해금 디버그 창(UnlockDebugView)을 UnlockManager와 같은 GameObject에 설치/제거한다(설계 137 §7). 게임 빌드와 디버그 도구 켜고 끄기는 다른 관심사라
    /// ManagerHierarchyInstaller와 분리했다. Bootstrap.unity를 열고 실행해야 한다.
    /// 걷어낼 때는 Remove 메뉴를 먼저 실행한 뒤 이 파일과 UnlockDebugView.cs(+.meta)를 지우고 DebugToolsBulkInstaller의 두 줄을 지운다.
    /// </summary>
    public static class UnlockDebugInstaller
    {
        [MenuItem("Tools/Game/Debug/Install/Unlock Debug")]
        public static void Install()
        {
            var manager = Object.FindFirstObjectByType<UnlockManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                Debug.LogWarning("씬에서 UnlockManager를 찾을 수 없다 - Bootstrap.unity를 열고 Build Bootstrap Scene을 먼저 실행하라.");
                return;
            }

            if (manager.gameObject.GetComponent<UnlockDebugView>() == null) Undo.AddComponent<UnlockDebugView>(manager.gameObject);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            Debug.Log("해금 디버그 창 설치 완료. Ctrl+S로 씬을 저장하라.");
        }

        [MenuItem("Tools/Game/Debug/Remove/Unlock Debug")]
        public static void Remove()
        {
            var manager = Object.FindFirstObjectByType<UnlockManager>(FindObjectsInactive.Include);
            if (manager == null) return;

            var component = manager.gameObject.GetComponent<UnlockDebugView>();
            if (component != null) Undo.DestroyObjectImmediate(component);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            Debug.Log("해금 디버그 창 제거 완료. Ctrl+S로 씬을 저장하라.");
        }
    }
}
