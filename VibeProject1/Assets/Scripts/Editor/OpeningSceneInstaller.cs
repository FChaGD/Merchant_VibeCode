using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// Opening 씬(설계 141 §4.1)을 get-or-create로 만든다 - 화면 없는 진입 전용 씬이라 SceneUIRoot와 재진입 장치만 둔다. 씬 파일이 없으면 만들고 빌드 설정에 등록한다.
    /// 재진입 장치는 단독 Play 때 Bootstrap을 거쳐 돌아오게 한다(Bootstrap 첫 씬 Hub가 먼저 뜬 뒤 Opening으로 돌아온다).
    /// </summary>
    public static class OpeningSceneInstaller
    {
        public const string ScenePath = "Assets/Scenes/Opening.unity";

        [MenuItem("Tools/Game/Build Opening Scene")]
        public static void BuildOpeningScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!System.IO.File.Exists(ScenePath))
                {
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                }
                else scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "SceneUIRoot") ?? new GameObject("SceneUIRoot");
            EditorUIBuilder.GetOrAddComponent<SceneUIRoot>(root);

            var guard = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "DebugBootstrapReentryGuard") ?? new GameObject("DebugBootstrapReentryGuard");
            EditorUIBuilder.GetOrAddComponent<Game.Core.DebugTools.DebugBootstrapReentryGuard>(guard);

            if (EditorBuildSettings.scenes.All(s => s.path != ScenePath))
            {
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Opening 씬 구성 완료 - 저장했다.");
        }
    }
}
