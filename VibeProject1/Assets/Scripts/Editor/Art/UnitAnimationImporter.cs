using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// ArtSource/UnitAnim/import.txt에 적힌 클립을 프로젝트로 가져와 UnitSpriteAnimationSet·Library를 만든다(설계 123 §5.2).
    /// 타이밍의 출처를 ArtSource 타이밍 파일 하나로 두기 위해, 데이터 에셋은 매번 이 메뉴가 다시 쓴다(인스펙터 수정은 덮어써짐).
    /// 타이밍에 쓰인 프레임만 복사해 미사용 시안 프레임이 프로젝트에 쌓이지 않게 하고, 설정에서 빠진 프레임 파일은 지운다. 재실행 안전.
    /// 클립마다 첫 프레임(서 있는 자세)의 몸(무기 제외 머리 위~발)을 기준으로 피벗(중심)·PPU(몸 높이=1유닛)를 맞춘다 - Ludo 출력은 클립마다
    /// 캔버스 크기와 여백이 달라, 맞추지 않으면 대기↔이동 전환 때 그림이 튄다.
    /// </summary>
    public static class UnitAnimationImporter
    {
        private const string OutputRoot = "Assets/Art/Units";
        private const string LibraryPath = OutputRoot + "/UnitSpriteAnimationLibrary.asset";
        private const string ImportFileName = "import.txt";
        private const byte AlphaThreshold = 128;

        private sealed class ClipSpec
        {
            public string MercenaryClass, View, Action, SourceFolder, TimingName;
            public bool Loop;
            // 타격 프레임(원본 프레임 번호, 1부터) - 0이면 없음(설계 124 §5.2).
            public int HitSourceFrame;
        }

        [MenuItem("Tools/Game/Art/Import Unit Animations")]
        public static void ImportAll()
        {
            var specs = ReadSpecs(out var errors);
            foreach (var e in errors) Debug.LogWarning("[UnitAnimationImporter] " + e);
            if (specs.Count == 0)
            {
                Debug.LogWarning("[UnitAnimationImporter] 가져올 클립이 없다: " + Path.Combine(UnitAnimTimingFile.RootPath, ImportFileName));
                return;
            }

            EnsureFolder(OutputRoot);
            var sets = new Dictionary<(string cls, string view), List<UnitSpriteClip>>();
            foreach (var spec in specs)
            {
                var clip = ImportClip(spec);
                if (clip == null) continue;
                var key = (spec.MercenaryClass, spec.View);
                if (!sets.TryGetValue(key, out var list)) sets[key] = list = new List<UnitSpriteClip>();
                list.Add(clip);
            }

            var entries = new List<UnitSpriteAnimationLibrary.Entry>();
            foreach (var group in sets.GroupBy(kv => kv.Key.cls))
            {
                UnitSpriteAnimationSet front = null;
                foreach (var kv in group)
                {
                    var set = GetOrCreateAsset<UnitSpriteAnimationSet>($"{OutputRoot}/{kv.Key.cls}_{kv.Key.view}.asset");
                    set.SetClips(kv.Value);
                    EditorUtility.SetDirty(set);
                    if (kv.Key.view == "Front") front = set;
                }
                entries.Add(new UnitSpriteAnimationLibrary.Entry(group.Key, front));
            }

            var library = GetOrCreateAsset<UnitSpriteAnimationLibrary>(LibraryPath);
            library.SetEntries(entries);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[UnitAnimationImporter] 클립 {sets.Sum(s => s.Value.Count)}개, 직업 {entries.Count}개 가져옴");
        }

        public static UnitSpriteAnimationLibrary LoadLibrary() => AssetDatabase.LoadAssetAtPath<UnitSpriteAnimationLibrary>(LibraryPath);

        // 줄 형식: "<유닛 종류> <모습> <동작>: <날짜>/<클립폴더> @ <타이밍파일이름> <loop|once> [hit=<원본 프레임 번호>]"
        private static List<ClipSpec> ReadSpecs(out List<string> errors)
        {
            errors = new List<string>();
            var specs = new List<ClipSpec>();
            foreach (var (key, value) in UnitAnimTimingFile.ReadKeyValueLines(Path.Combine(UnitAnimTimingFile.RootPath, ImportFileName)))
            {
                var head = key.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var at = value.Split('@');
                var tail = at.Length == 2 ? at[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
                if (head.Length != 3 || at.Length != 2 || tail.Length < 1)
                {
                    errors.Add("형식 오류: " + key + ": " + value);
                    continue;
                }
                specs.Add(new ClipSpec
                {
                    MercenaryClass = head[0], View = head[1], Action = head[2],
                    SourceFolder = at[0].Trim(), TimingName = tail[0],
                    Loop = tail.Length < 2 || tail[1] != "once",
                    HitSourceFrame = ParseHit(tail, out var hitError),
                });
                // 오타로 타격 프레임이 빠지면 공격이 조용히 즉시 피해로 돌아가므로 경고로 드러낸다(검진 #2).
                if (hitError != null) errors.Add($"{hitError}: {key}: {value}");
            }
            return specs;
        }

        // 줄 끝 선택 항목 "hit=<원본 프레임 번호>"(설계 124 §5.2). 항목이 있는데 1 이상 정수가 아니면 error를 채우고 0(타격 프레임 없음).
        private static int ParseHit(string[] tail, out string error)
        {
            error = null;
            foreach (var token in tail)
            {
                if (!token.StartsWith("hit=")) continue;
                if (int.TryParse(token.Substring(4), out var n) && n > 0) return n;
                error = $"hit 값 오류({token}) - 타격 프레임 없이 가져온다";
                return 0;
            }
            return 0;
        }

        private static UnitSpriteClip ImportClip(ClipSpec spec)
        {
            var sourceDir = Path.Combine(UnitAnimTimingFile.RootPath, spec.SourceFolder);
            var framesDir = Path.Combine(sourceDir, "frames_png");
            var clipFolder = Path.GetFileName(spec.SourceFolder);
            var timingPath = Path.Combine(Path.GetDirectoryName(sourceDir) ?? "", spec.TimingName + ".txt");
            var timing = UnitAnimTimingFile.ReadTiming(timingPath);
            if (!timing.TryGetValue(clipFolder, out var seq))
            {
                Debug.LogWarning($"[UnitAnimationImporter] {timingPath}에 {clipFolder} 타이밍이 없다");
                return null;
            }

            var sourceFrames = Directory.Exists(framesDir) ? Directory.GetFiles(framesDir, "*.png").OrderBy(f => f).ToArray() : Array.Empty<string>();
            if (sourceFrames.Length == 0)
            {
                Debug.LogWarning("[UnitAnimationImporter] 프레임 없음: " + framesDir);
                return null;
            }

            var (pivot, ppu) = MeasureFirstFrame(sourceFrames[0]);
            var destFolder = $"{OutputRoot}/{spec.MercenaryClass}/{spec.View}/{spec.Action}";
            EnsureFolder(destFolder);

            var used = seq.Select(s => Mathf.Clamp(s.frame, 1, sourceFrames.Length)).Distinct().ToList();
            var keep = new HashSet<string>();
            foreach (var number in used)
            {
                var dest = $"{destFolder}/f{number:00}.png";
                keep.Add(dest);
                File.Copy(sourceFrames[number - 1], dest, true);
                AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceSynchronousImport);
                ApplySpriteSettings(dest, pivot, ppu);
            }
            foreach (var stale in Directory.GetFiles(destFolder, "*.png").Select(p => p.Replace('\\', '/')))
                if (!keep.Contains(stale)) AssetDatabase.DeleteAsset(stale);

            var frames = seq.Select(s => AssetDatabase.LoadAssetAtPath<Sprite>($"{destFolder}/f{Mathf.Clamp(s.frame, 1, sourceFrames.Length):00}.png")).ToArray();
            var seconds = seq.Select(s => s.seconds).ToArray();
            // 타격 프레임은 원본 번호로 적고 클립에는 타이밍 순서상 위치(처음 나오는 곳)로 저장한다 - 같은 원본 프레임을 여러 번 쓰는 타이밍이 있어서.
            int[] eventFrames = null;
            if (spec.HitSourceFrame > 0)
            {
                var hitIndex = seq.FindIndex(s => s.frame == spec.HitSourceFrame);
                if (hitIndex < 0) Debug.LogWarning($"[UnitAnimationImporter] {spec.SourceFolder}: hit={spec.HitSourceFrame}이 타이밍에 없다 - 타격 프레임 없이 가져온다");
                else eventFrames = new[] { hitIndex };
            }
            return new UnitSpriteClip(spec.Action, frames, seconds, spec.Loop, eventFrames);
        }

        // 무기를 뺀 몸("머리 위~발")으로 크기·피벗을 맞춘다 - 전체 그림 영역으로 맞추면 칼끝이 발보다 아래로 내려온 클립(검사 대기)만
        // 몸이 작게·위로 치우쳐 나와 대기↔이동 전환 때 크기가 바뀌어 보였다(기획 122 §7.1, 2026-11-26).
        // 발 = 캐릭터 폭 가운데 35~75% 세로 띠의 최저점(무기는 좌우로 뻗어 이 띠 아래로 내려오지 않는다), 가로 피벗 = 머리(위 40%) 폭의 중심.
        private static (Vector2 pivot, float ppu) MeasureFirstFrame(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                tex.LoadImage(File.ReadAllBytes(path));
                var px = tex.GetPixels32();
                int w = tex.width, h = tex.height, minX = w, maxX = -1, minY = h, maxY = -1;
                for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    if (px[y * w + x].a < AlphaThreshold) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
                if (maxX < 0) return (new Vector2(0.5f, 0.5f), h);

                // GetPixels32는 아래쪽 행부터 - y가 작을수록 아래(발), maxY가 머리 위.
                int bandL = minX + (maxX - minX) * 35 / 100, bandR = minX + (maxX - minX) * 75 / 100, feet = maxY;
                for (var y = minY; y <= maxY && feet == maxY; y++)
                for (var x = bandL; x <= bandR; x++)
                    if (px[y * w + x].a >= AlphaThreshold) { feet = y; break; }

                int headBottom = maxY - (maxY - feet) * 40 / 100, headL = w, headR = -1;
                for (var y = headBottom; y <= maxY; y++)
                for (var x = minX; x <= maxX; x++)
                {
                    if (px[y * w + x].a < AlphaThreshold) continue;
                    if (x < headL) headL = x;
                    if (x > headR) headR = x;
                }

                var bodyHeight = maxY - feet + 1;
                var pivot = new Vector2((headL + headR + 1) * 0.5f / w, (feet + maxY + 1) * 0.5f / h);
                return (pivot, bodyHeight);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void ApplySpriteSettings(string path, Vector2 pivot, float ppu)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = ppu;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static T GetOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
