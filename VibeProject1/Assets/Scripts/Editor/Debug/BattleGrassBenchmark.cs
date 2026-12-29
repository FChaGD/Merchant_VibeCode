using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// 풀 최적화 검사(기획 164 §5.2, Docs/설계/165번 §7) - 배틀 테스트 씬 Play 중에 최대 전장·30 대 30을 만들고 풀을 켬/끔 번갈아 잰다.
    /// 시작 배치와 난전 상태에서 각각 전투를 멈추고 잰다 - 진행 중에는 밀린 틱이 한 프레임에 몰려 켬/끔 차이가 묻힌다. 진행 구간은 프레임 간격만 적는다.
    /// </summary>
    internal static class BattleGrassBenchmark
    {
        private const int UnitsPerSide = 30;
        private const int MaxGrid = 50;
        private const int WarmupFrames = 60;
        private const int SettleFrames = 6;   // 켬/끔 직후 프레임과 GPU 지연분은 버린다
        private const int SampleFrames = 20;
        private const int Rounds = 10;
        private const double PhaseLimitSeconds = 20;
        private const double BattleSeconds = 12;
        private const int Width = 1920;
        private const int Height = 1080;
        public const string ResultPath = "Logs/BattleGrassBenchmark.txt";

        private static readonly string[] Names = { "CPU 메인(ms)", "CPU 렌더(ms)", "GPU(ms)", "할당(B)", "SetPass", "그리기" };
        private static ProfilerRecorder[] recorders;
        private static List<double>[] on, off;
        private static BattleTestSimulationRule rule;
        private static GameObject grassRoot;
        private static StringBuilder report;
        private static RenderTexture target;
        private static Camera camera;
        private static int phase, step, lastFrame;
        private static double phaseStart;
        private static bool running;

        [MenuItem("Tools/Game/Debug/Measure Battle Grass (30 vs 30)")]
        private static void Run()
        {
            if (running)
            {
                Debug.LogWarning("이미 측정 중이다 - 끝난 뒤 다시 실행한다.");
                return;
            }
            rule = UnityEngine.Object.FindFirstObjectByType<BattleTestSimulationRule>();
            var floor = UnityEngine.Object.FindFirstObjectByType<BattleBackgroundGridView>();
            var grass = UnityEngine.Object.FindFirstObjectByType<BattleGrassView>();
            if (!Application.isPlaying || rule == null || floor == null || grass == null)
            {
                Debug.LogWarning("배틀 테스트 씬을 Play한 상태에서 실행한다.");
                return;
            }

            Application.runInBackground = true;
            rule.FieldLayout.ColumnCount = MaxGrid;
            rule.FieldLayout.RowCount = MaxGrid;
            var allyKinds = new[] { "ShieldBearer", "Warrior", "Archer" };
            for (var i = 0; i < UnitsPerSide; i++)
            {
                var x = i % 20 * 1.2f - 11.4f;
                var y = i / 20 * 1.2f;
                rule.Spawn(BattleTestUnitKind.Ally(allyKinds[i % allyKinds.Length]), new Vector2(x, -y - 2f));
                rule.Spawn(BattleTestUnitKind.Enemy("Marauder"), new Vector2(x, y + 2f));
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            floor.ConfigureField(rule.FieldLayout.ComputeSpawnRadius(rule.FieldLayout.Extent));
            var configureMs = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            floor.ConfigureField(rule.FieldLayout.ComputeSpawnRadius(rule.FieldLayout.Extent));
            rule.Evaluate(_ => { });
            rule.Pause();
            grassRoot = grass.transform.Find("GrassRows").gameObject;

            // Game 뷰 크기와 무관하게 같은 해상도로 그린다.
            camera = Camera.main;
            target = new RenderTexture(Width, Height, 24);
            camera.targetTexture = target;

            report = new StringBuilder();
            report.AppendLine($"화면 {camera.pixelWidth}x{camera.pixelHeight}, 줌 {camera.orthographicSize:F1}, 줄 {grassRoot.transform.childCount}, 바닥+풀 준비 첫 회 {configureMs:F1}ms");
            recorders = new[]
            {
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "CPU Main Thread Frame Time"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "CPU Render Thread Frame Time"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "GPU Frame Time"),
                ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"),
            };
            phase = 0;
            BeginPhase();
            running = true;
            EditorApplication.update += Tick;
        }

        private static void BeginPhase()
        {
            step = -WarmupFrames;
            lastFrame = Time.frameCount;
            phaseStart = EditorApplication.timeSinceStartup;
            on = Names.Select(_ => new List<double>()).ToArray();
            off = Names.Select(_ => new List<double>()).ToArray();
        }

        private static void Tick()
        {
            if (!Application.isPlaying || grassRoot == null) { Finish("중단됨"); return; }
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            step++;
            if (phase == 1)
            {
                var elapsed = EditorApplication.timeSinceStartup - phaseStart;
                if (elapsed < BattleSeconds) return;
                report.AppendLine($"[전투 진행 {elapsed:F0}초, 풀 켬] 프레임 간격 평균 {elapsed * 1000 / (step + WarmupFrames):F1}ms");
                rule.Pause();
                phase = 2;
                BeginPhase();
                return;
            }
            if (step < 0) return;

            const int block = SettleFrames + SampleFrames;
            var blockIndex = step / block;
            var isOn = blockIndex % 2 == 0;
            if (grassRoot.activeSelf != isOn) grassRoot.SetActive(isOn);
            if (step % block >= SettleFrames)
            {
                var samples = isOn ? on : off;
                for (var i = 0; i < recorders.Length; i++)
                {
                    if (recorders[i].Valid) samples[i].Add(recorders[i].LastValue * (i < 3 ? 1e-6 : 1.0));
                }
            }

            if (blockIndex < Rounds * 2 && EditorApplication.timeSinceStartup - phaseStart < PhaseLimitSeconds) return;
            WritePhase();
            if (phase == 0) { phase = 1; grassRoot.SetActive(true); rule.ResumeSimulation(); BeginPhase(); }
            else Finish(null);
        }

        private static void WritePhase()
        {
            report.AppendLine(phase == 0 ? "[시작 배치에서 정지]" : "[난전 중 정지]");
            for (var i = 0; i < Names.Length; i++)
            {
                if (off[i].Count == 0 || on[i].Count == 0) { report.AppendLine($"  {Names[i]}: 측정 불가"); continue; }
                var a = Median(off[i]);
                var b = Median(on[i]);
                report.AppendLine($"  {Names[i]}: 풀 끔 {a:F2} / 켬 {b:F2} / 차이 {b - a:+0.00;-0.00} (표본 {off[i].Count}·{on[i].Count})");
            }
        }

        private static double Median(List<double> values)
        {
            values.Sort();
            return values[values.Count / 2];
        }

        private static void Finish(string note)
        {
            EditorApplication.update -= Tick;
            running = false;
            foreach (var recorder in recorders) recorder.Dispose();
            if (grassRoot != null) grassRoot.SetActive(true);
            if (camera != null) camera.targetTexture = null;
            if (target != null) UnityEngine.Object.Destroy(target);
            if (note != null) report.AppendLine(note);
            Directory.CreateDirectory("Logs");
            File.WriteAllText(ResultPath, report.ToString());
            Debug.Log($"풀 최적화 검사 결과({ResultPath})\n{report}");
        }
    }
}
