using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// 전투 반복 실행 메뉴(설계 160 §6). 조건 파일을 읽어 결과 파일을 남긴다. CLI가 메인 스레드를 5초까지만 기다리므로 한 번에 돌리지 않고
    /// 에디터 갱신마다 조금씩 나눠 돌린다 - 완료는 결과 파일이 생긴 것으로 안다(시작할 때 옛 결과를 지운다).
    /// </summary>
    public static class BattleBatchMenu
    {
        private const double SliceSeconds = 0.25;

        private static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../BattleBatch"));
        private static string RequestPath => Path.Combine(Folder, "request.json");
        private static string ResultPath => Path.Combine(Folder, "result.md");

        private static BattleBatchRequest request;
        private static readonly List<BattleBatchScenarioResult> results = new();
        private static BattleBatchArena arena;
        private static double startedAt;

        [MenuItem("Tools/Game/Debug/Run Battle Batch")]
        public static void Run()
        {
            if (request != null)
            {
                Debug.LogWarning("전투 반복 실행이 이미 진행 중이다.");
                return;
            }

            File.Delete(ResultPath);
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play 중에는 실행하지 않는다.");
                request = Parse(File.ReadAllText(RequestPath));
            }
            catch (Exception exception)
            {
                Finish(exception);
                return;
            }

            startedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += Step;
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            EditorApplication.playModeStateChanged += CancelOnPlay;
        }

        public static BattleBatchRequest Parse(string json)
        {
            var parsed = JsonUtility.FromJson<BattleBatchRequest>(json);
            if (parsed == null || parsed.scenarios.Count == 0) throw new ArgumentException("조건(scenarios)이 없다.");
            if (parsed.battles < 1) throw new ArgumentException("판수(battles)는 1 이상이다.");
            return parsed;
        }

        private static void Step()
        {
            try
            {
                var sliceEnd = EditorApplication.timeSinceStartup + SliceSeconds;
                while (EditorApplication.timeSinceStartup < sliceEnd)
                {
                    arena ??= new BattleBatchArena(request.scenarios[results.Count]);
                    arena.Result.Records.Add(arena.RunBattle(request.seed + arena.Result.Records.Count));
                    if (arena.Result.Records.Count < request.battles) continue;

                    results.Add(arena.Result);
                    CloseArena();
                    if (results.Count < request.scenarios.Count) continue;
                    Finish(null);
                    return;
                }
            }
            catch (Exception exception)
            {
                Finish(exception);
            }
        }

        private static void CancelOnPlay(PlayModeStateChange _) => Cancel();

        private static void Cancel() => Finish(new OperationCanceledException("Play 전환이나 재컴파일로 중단됐다."));

        private static void Finish(Exception error)
        {
            EditorApplication.update -= Step;
            AssemblyReloadEvents.beforeAssemblyReload -= Cancel;
            EditorApplication.playModeStateChanged -= CancelOnPlay;
            CloseArena();

            Directory.CreateDirectory(Folder);
            File.WriteAllText(ResultPath, error == null
                ? BattleBatchReport.Build(results, EditorApplication.timeSinceStartup - startedAt)
                : $"# 전투 반복 실행 실패\n\n{error.Message}\n");
            if (error == null) Debug.Log($"전투 반복 실행 완료: {ResultPath}");
            else Debug.LogError($"전투 반복 실행 실패: {error}");
            results.Clear();
            request = null;
        }

        private static void CloseArena()
        {
            arena?.Dispose();
            arena = null;
        }
    }
}
