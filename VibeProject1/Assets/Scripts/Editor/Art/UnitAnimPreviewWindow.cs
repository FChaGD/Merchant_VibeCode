using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// 유닛 애니메이션 시험 생성본(Ludo)을 원래 타이밍·카툰 타이밍으로 나란히 재생하는 에디터 전용 미리보기 창(기획 122 §7).
    /// GIF 뷰어는 20ms 미만 지연을 100ms로 바꿔 재생해 프레임별 길이가 다른 카툰 타이밍이 깨져 보이므로, 에디터 시간으로 직접 재생한다.
    /// 프레임 PNG는 Assets로 들여오지 않고 저장소 루트의 ArtSource/UnitAnim/&lt;날짜&gt;/에서 바로 읽는다 - 채택 전 시안을 임포트하면
    /// 프로젝트에 미사용 에셋이 남기 때문. 작업 공간(ArtSource)과 채택 공간(Assets)의 경계이기도 하다 - 카툰 칸의 "채택 내보내기"가
    /// 그 칸의 클립·타이밍을 Unity 에셋으로 한 번 변환한다(설계 126 §5.2). 게임 런타임 코드와는 무관하다.
    /// </summary>
    public sealed class UnitAnimPreviewWindow : EditorWindow
    {
        private const string TimingFilePattern = "cartoon_timing_*.txt";
        private const string LabelFileName = "labels.txt";

        private sealed class Clip
        {
            public string Name;
            public string Label;
            public Texture2D[] Frames;
            public float RawFrameSeconds;
            public List<List<(int frame, float seconds)>> Cartoons; // 타이밍 파일 순서와 같음, 없으면 null 항목
        }

        [Serializable]
        private sealed class Meta
        {
            public float duration;
            public int num_frames;
        }

        private readonly List<Clip> clips = new List<Clip>();
        private string[] dateFolders = Array.Empty<string>();
        private int dateIndex;
        private float cellSize = 220f;
        private float speed = 1f;
        private bool paused;
        private double playTime;
        private double lastTick;
        private Color background = new Color(0.47f, 0.56f, 0.32f);
        private readonly List<string> timingNames = new List<string>();
        // 행(카툰 타이밍)별 파일 전체 경로 - 내보내기 입력.
        private readonly List<string> timingPaths = new List<string>();
        private string status = "";

        [MenuItem("Tools/Game/Art/Unit Anim Preview")]
        public static void Open() => GetWindow<UnitAnimPreviewWindow>("Unit Anim Preview");

        private static string RootPath => UnitAnimTimingFile.RootPath;

        private void OnEnable()
        {
            ScanDates();
            Load();
            lastTick = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            Unload();
        }

        // 미리보기 창이라 매 에디터 업데이트마다 다시 그린다(게임 런타임 규칙의 Update 폴링 금지와 무관).
        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (!paused) playTime += (now - lastTick) * speed;
            lastTick = now;
            Repaint();
        }

        private void ScanDates()
        {
            dateFolders = Directory.Exists(RootPath)
                // 날짜 이름 폴더만 - 같은 위치의 tools/ 등 작업 폴더는 제외
                ? Directory.GetDirectories(RootPath).Select(Path.GetFileName)
                    .Where(n => System.Text.RegularExpressions.Regex.IsMatch(n, @"^\d{4}-\d{2}-\d{2}$")).OrderBy(n => n).ToArray()
                : Array.Empty<string>();
            dateIndex = Mathf.Max(0, dateFolders.Length - 1);
        }

        private void Unload()
        {
            foreach (var c in clips)
                foreach (var t in c.Frames)
                    if (t != null) DestroyImmediate(t);
            clips.Clear();
        }

        private void Load()
        {
            Unload();
            if (dateFolders.Length == 0)
            {
                status = "폴더 없음: " + RootPath;
                return;
            }

            string dir = Path.Combine(RootPath, dateFolders[dateIndex]);
            // 타이밍 파일 하나가 한 줄(행) - 버전별로 파일을 늘려 같은 화면에서 비교한다.
            var timingFiles = Directory.GetFiles(dir, TimingFilePattern).OrderBy(f => f).ToArray();
            var timings = timingFiles.Select(ReadTiming).ToList();
            timingNames.Clear();
            timingPaths.Clear();
            timingPaths.AddRange(timingFiles);
            timingNames.AddRange(timingFiles.Select(f => Path.GetFileNameWithoutExtension(f).Replace("cartoon_timing_", "카툰 ")));
            var labels = ReadLabels(Path.Combine(dir, LabelFileName));
            foreach (string clipDir in Directory.GetDirectories(dir).OrderBy(d => d))
            {
                string framesDir = Path.Combine(clipDir, "frames_png");
                if (!Directory.Exists(framesDir)) continue;

                var frames = Directory.GetFiles(framesDir, "*.png").OrderBy(f => f).Select(LoadTexture).ToArray();
                if (frames.Length == 0) continue;

                string name = Path.GetFileName(clipDir);
                // 표시 이름이 "-"이면 폐기된 시안이라 숨긴다.
                if (labels.TryGetValue(name, out var shown) && shown == "-") continue;
                float duration = frames.Length / 12f;
                string metaPath = Path.Combine(clipDir, "meta.json");
                if (File.Exists(metaPath))
                {
                    var meta = JsonUtility.FromJson<Meta>(File.ReadAllText(metaPath));
                    if (meta.duration > 0f) duration = meta.duration;
                }

                clips.Add(new Clip
                {
                    Name = name,
                    Label = labels.TryGetValue(name, out var label) ? label : name,
                    Frames = frames,
                    RawFrameSeconds = duration / frames.Length,
                    Cartoons = timings.Select(t => t.TryGetValue(name, out var seq) ? seq : null).ToList(),
                });
            }

            clips.Sort((a, b) => string.CompareOrdinal(a.Label, b.Label));
            status = $"{dateFolders[dateIndex]}: 클립 {clips.Count}개, 타이밍 파일 {timingFiles.Length}개";
        }

        private static Texture2D LoadTexture(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            tex.LoadImage(File.ReadAllBytes(path));
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        // 형식: "폴더이름: 표시 이름" - 판단 대화에서 쓰는 A/B/C 기호를 창에도 같게 보이려고 폴더 이름과 분리했다.
        private static Dictionary<string, string> ReadLabels(string path) =>
            UnitAnimTimingFile.ReadKeyValueLines(path).GroupBy(kv => kv.key).ToDictionary(g => g.Key, g => g.Last().value);

        // 해석 규칙은 가져오기 메뉴와 공유(UnitAnimTimingFile) - 창에서 맞춘 타이밍이 게임에 그대로 들어가게 하기 위함.
        private static Dictionary<string, List<(int frame, float seconds)>> ReadTiming(string path) => UnitAnimTimingFile.ReadTiming(path);

        private void OnGUI()
        {
            DrawToolbar();
            if (clips.Count == 0)
            {
                EditorGUILayout.HelpBox(status, MessageType.Info);
                return;
            }

            var labelStyle = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = Color.white } };
            float labelH = 34f;
            float y0 = GUILayoutUtility.GetLastRect().yMax + 6f;
            float x0 = 6f;
            var rowNames = new List<string> { "원본 타이밍" };
            rowNames.AddRange(timingNames);
            // 줄이 늘어도 모든 줄이 창 안에 보이도록 칸 크기를 창 높이에 맞춰 줄인다(슬라이더 값은 상한).
            float fit = (position.height - y0) / rowNames.Count - labelH - 6f;
            float size = Mathf.Max(20f, Mathf.Min(cellSize, fit));
            float rowH = size + labelH + 6f;
            float colW = Mathf.Max(size, 150f); // 작은 크기에서도 라벨이 겹치지 않게 칸 폭은 최소 150

            for (int row = 0; row < rowNames.Count; row++)
            {
                for (int col = 0; col < clips.Count; col++)
                {
                    var clip = clips[col];
                    var cell = new Rect(x0 + col * (colW + 6f), y0 + row * rowH, colW, size + labelH);
                    EditorGUI.DrawRect(cell, background);

                    int frame = row == 0 ? RawFrame(clip) : CartoonFrame(clip.Cartoons[row - 1], clip.Frames.Length);
                    string label = frame < 0 ? $"{clip.Label}\n{rowNames[row]}: 타이밍 없음" : $"{clip.Label}  #{frame + 1}\n{rowNames[row]}";
                    GUI.Label(new Rect(cell.x + 4f, cell.y + 1f, cell.width, labelH), label, labelStyle);
                    if (frame < 0) continue;
                    if (row > 0 && GUI.Button(new Rect(cell.xMax - 62f, cell.y + 2f, 58f, 16f), "채택", EditorStyles.miniButton))
                        UnitAnimExportDialog.Open($"{dateFolders[dateIndex]}/{clip.Name}", timingPaths[row - 1]);

                    var tex = clip.Frames[frame];
                    var area = new Rect(cell.x + (colW - size) * 0.5f, cell.y + labelH, size, size);
                    float scale = Mathf.Min(area.width / tex.width, area.height / tex.height);
                    float w = tex.width * scale, h = tex.height * scale;
                    // 발 위치를 칸 바닥에 맞춘다(모델마다 프레임 크기가 달라도 비교가 쉽도록)
                    GUI.DrawTexture(new Rect(area.x + (area.width - w) * 0.5f, area.yMax - h, w, h), tex, ScaleMode.StretchToFill, true);
                }
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (dateFolders.Length > 0)
                {
                    int next = EditorGUILayout.Popup(dateIndex, dateFolders, EditorStyles.toolbarPopup, GUILayout.Width(110));
                    if (next != dateIndex) { dateIndex = next; Load(); }
                }
                if (GUILayout.Button("다시 읽기", EditorStyles.toolbarButton, GUILayout.Width(70))) { ScanDates(); Load(); }
                if (GUILayout.Button(paused ? "재생" : "정지", EditorStyles.toolbarButton, GUILayout.Width(45))) paused = !paused;
                if (GUILayout.Button("처음부터", EditorStyles.toolbarButton, GUILayout.Width(60))) playTime = 0;
                GUILayout.Label("속도", GUILayout.Width(28));
                speed = GUILayout.HorizontalSlider(speed, 0.1f, 2f, GUILayout.Width(80));
                GUILayout.Label(speed.ToString("0.00") + "x", GUILayout.Width(40));
                GUILayout.Label("크기", GUILayout.Width(28));
                cellSize = GUILayout.HorizontalSlider(cellSize, 33f, 400f, GUILayout.Width(100));
                GUILayout.Label(((int)cellSize) + "px", GUILayout.Width(44));
                if (GUILayout.Button("게임 33px", EditorStyles.toolbarButton, GUILayout.Width(65))) cellSize = 33f;
                if (GUILayout.Button("1m 55px", EditorStyles.toolbarButton, GUILayout.Width(60))) cellSize = 55f;
                background = EditorGUILayout.ColorField(GUIContent.none, background, false, false, false, GUILayout.Width(40));
                GUILayout.FlexibleSpace();
            }
            GUILayout.Label(status, EditorStyles.miniLabel);
        }

        private int RawFrame(Clip clip)
        {
            int n = clip.Frames.Length;
            return (int)(playTime / clip.RawFrameSeconds) % n;
        }

        private int CartoonFrame(List<(int frame, float seconds)> seq, int frameCount)
        {
            if (seq == null) return -1;
            float total = seq.Sum(s => s.seconds);
            double t = playTime % total;
            foreach (var (frame, seconds) in seq)
            {
                if (t < seconds) return Mathf.Clamp(frame - 1, 0, frameCount - 1);
                t -= seconds;
            }
            return Mathf.Clamp(seq[seq.Count - 1].frame - 1, 0, frameCount - 1);
        }
    }
}
