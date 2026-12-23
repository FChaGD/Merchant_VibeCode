using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Core.Editor.Art
{
    public sealed class UnitAnimExportRequest
    {
        public string UnitKind;
        // 공용 컨트롤러 상태 이름(Idle·Walk·Run·Attack 및 _Left·_Right, 설계 129·154).
        public string Action;
        // ArtSource/UnitAnim 기준 "날짜/클립폴더".
        public string SourceFolder;
        // 카툰 타이밍 파일 전체 경로.
        public string TimingFile;
        // 타격 원본 프레임 번호(1부터), 공격 계열만. 0 = 없음.
        public int HitSourceFrame;
        // 기본 클립(Idle·Walk·Attack)의 그림 방향(설계 127·129) - 기본 클립 내보내기 때만 그 상태 칸에 저장, 다른 동작은 기존 값 유지.
        public UnitArtFacing Facing;
    }

    public sealed class UnitAnimExportResult
    {
        public bool Ok;
        public string Error;
        public string ClipPath;
        public string ScaleWarning;
    }

    /// <summary>
    /// 작업 공간(ArtSource/UnitAnim)의 채택 시안을 채택 공간(Assets/Art/Units)의 Unity 표준 에셋으로 한 번 변환한다(설계 126 §5.2).
    /// 채택 뒤에는 Unity 클립이 재생 구성의 정본이라, 이미 있는 클립을 다시 내보내면 Unity에서 고친 내용이 덮어써진다 - 덮어쓰기 확인은
    /// 호출부(UnitAnimExportDialog) 책임. Animation 창에서 다른 프레임으로 바꿀 수 있도록 원본 클립 폴더의 프레임을 전부 복사한다.
    /// 공용 컨트롤러·Override·라이브러리는 get-or-create라 재실행 안전.
    /// </summary>
    public static class UnitAnimationExporter
    {
        public const string OutputRoot = "Assets/Art/Units";
        public const string View = "Front";
        private const string BaseControllerPath = OutputRoot + "/UnitBase.controller";
        private const string LibraryPath = OutputRoot + "/UnitAnimatorLibrary.asset";
        private const string ExportRecordName = "export.txt";
        private const float FrameRate = 60f;
        private const byte AlphaThreshold = 128;
        // 같은 캐릭터 대기 클립과 머리 폭(유닛 환산)이 이만큼 넘게 다르면 첫 프레임이 서 있는 자세가 아니라고 보고 경고한다(§5.5).
        private const float ScaleTolerance = 0.05f;

        public static string ClipFolder(string unitKind, string action) => $"{OutputRoot}/{unitKind}/{View}/{action}";
        public static string ClipAssetPath(string unitKind, string action) => $"{ClipFolder(unitKind, action)}/{unitKind}_{View}_{action}.anim";
        private static string OverridePath(string unitKind) => $"{OutputRoot}/{unitKind}/{unitKind}_{View}.overrideController";

        public static UnitAnimatorLibrary LoadLibrary() => AssetDatabase.LoadAssetAtPath<UnitAnimatorLibrary>(LibraryPath);

        public static UnitAnimatorLibrary LoadOrCreateLibrary()
        {
            var library = LoadLibrary();
            if (library != null) return library;
            EnsureFolder(OutputRoot);
            library = ScriptableObject.CreateInstance<UnitAnimatorLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            return library;
        }

        public static UnitAnimExportResult Export(UnitAnimExportRequest req)
        {
            var error = Validate(req, out var sourceFrames, out var timeline);
            if (error != null) return new UnitAnimExportResult { Error = error };

            var baseController = GetOrCreateBaseController();
            var folder = ClipFolder(req.UnitKind, req.Action);
            EnsureFolder(folder);
            var sprites = CopyFrames(sourceFrames, folder, out var headWidthUnits);

            var clipPath = ClipAssetPath(req.UnitKind, req.Action);
            var clip = BuildClip(clipPath, sprites, timeline, !UnitAnimatorNames.IsAttack(req.Action));
            var aoc = GetOrCreateOverride(req.UnitKind, baseController);
            aoc[UnitAnimatorNames.PlaceholderClipName(req.Action)] = clip;
            EditorUtility.SetDirty(aoc);
            RegisterInLibrary(req, aoc);
            WriteRecord(folder, req, timeline);
            AssetDatabase.SaveAssets();
            // 새 프레임은 원본 규격 그대로라 같은 종류의 다른 클립과 크기·밀도·기준점이 다르다 - 종류 전체를 다시 맞춘다(설계 129 §5.5).
            UnitClipNormalizer.NormalizeKind(req.UnitKind);
            UnitAtlasBuilder.UpdateKind(req.UnitKind);

            return new UnitAnimExportResult { Ok = true, ClipPath = clipPath, ScaleWarning = CheckScale(req, headWidthUnits) };
        }

        private static string Validate(UnitAnimExportRequest req, out string[] sourceFrames, out UnitClipTimeline timeline)
        {
            sourceFrames = Array.Empty<string>();
            timeline = null;
            if (string.IsNullOrWhiteSpace(req.UnitKind) || req.UnitKind.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || req.UnitKind.Contains(' '))
                return "유닛 종류 이름이 비었거나 파일 이름에 쓸 수 없는 문자가 있다";
            if (!UnitAnimatorNames.States.Contains(req.Action)) return "동작은 " + string.Join("·", UnitAnimatorNames.States) + " 중 하나";
            if (UnitAnimatorNames.IsAttack(req.Action) && req.HitSourceFrame <= 0) return "공격은 타격 프레임이 필요하다";

            var framesDir = Path.Combine(UnitAnimTimingFile.RootPath, req.SourceFolder, "frames_png");
            sourceFrames = Directory.Exists(framesDir) ? Directory.GetFiles(framesDir, "*.png").OrderBy(f => f).ToArray() : Array.Empty<string>();
            if (sourceFrames.Length == 0) return "프레임 없음: " + framesDir;

            var clipName = Path.GetFileName(req.SourceFolder);
            if (!UnitAnimTimingFile.ReadTiming(req.TimingFile).TryGetValue(clipName, out var seq))
                return $"{Path.GetFileName(req.TimingFile)}에 {clipName} 타이밍이 없다";
            var frameCount = sourceFrames.Length;
            var outOfRange = seq.FirstOrDefault(s => s.frame < 1 || s.frame > frameCount);
            if (outOfRange.frame != 0) return $"타이밍의 프레임 {outOfRange.frame}이 원본 프레임 수({sourceFrames.Length})를 벗어난다";

            try
            {
                timeline = UnitClipTimeline.Build(seq, UnitAnimatorNames.IsAttack(req.Action) ? req.HitSourceFrame : 0, FrameRate);
            }
            catch (ArgumentException e)
            {
                return e.Message;
            }
            return ValidateBaseClipExists(req) ?? ValidateAttackTiming(req, timeline);
        }

        // 방향 전용 클립(_Left·_Right)은 같은 상태 기본 클립이 먼저 있어야 한다(설계 127 규칙을 대기·걷기로 확장, 129 §5.5) - 대체 규칙의 마지막이 기본 클립이기 때문.
        private static string ValidateBaseClipExists(UnitAnimExportRequest req)
        {
            if (!UnitAnimatorNames.IsDirectional(req.Action)) return null;
            var baseState = UnitAnimatorNames.BaseOf(req.Action);
            var aoc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverridePath(req.UnitKind));
            return UnitAttackTimingReader.HasClip(aoc, baseState) ? null : $"{req.UnitKind}에 기본 {baseState} 클립이 없다 - 기본 클립을 먼저 내보내라";
        }

        // 설계 127 §5.4 - 시뮬레이션은 유닛당 타격 값 하나(기본 클립)만 받으므로 방향별 클립은 기본과 타이밍이 같아야 한다.
        // 전용 클립은 기본 클립이 먼저 있어야 하고, 기본을 다시 내보낼 때도 이미 있는 전용 클립과 맞아야 한다.
        private static string ValidateAttackTiming(UnitAnimExportRequest req, UnitClipTimeline timeline)
        {
            if (!UnitAnimatorNames.IsAttack(req.Action)) return null;
            var aoc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverridePath(req.UnitKind));
            var timing = new UnitAttackTiming(timeline.HitTime, timeline.Length);
            if (req.Action != UnitAnimatorNames.Attack)
                return UnitAttackTimingReader.Describe(req.Action, UnitAttackTimingReader.Read(aoc), timing);
            foreach (var side in new[] { UnitAnimatorNames.AttackLeft, UnitAnimatorNames.AttackRight })
            {
                if (!UnitAttackTimingReader.HasClip(aoc, side)) continue;
                var mismatch = UnitAttackTimingReader.Describe(side, timing, UnitAttackTimingReader.Read(aoc, side));
                if (mismatch != null) return "기본 공격을 이 타이밍으로 바꾸면 " + mismatch;
            }
            return null;
        }

        // 공용 컨트롤러 - 상태 12개(설계 129·154), 전이 없음(상태는 코드가 정한다, 설계 126 §5.1). 각 상태 Motion은 자리표시 빈 클립.
        internal static AnimatorController GetOrCreateBaseController()
        {
            EnsureFolder(OutputRoot);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath) ?? AnimatorController.CreateAnimatorControllerAtPath(BaseControllerPath);
            var machine = controller.layers[0].stateMachine;
            foreach (var state in UnitAnimatorNames.States)
            {
                var placeholderPath = $"{OutputRoot}/{UnitAnimatorNames.PlaceholderClipName(state)}.anim";
                var placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(placeholderPath);
                if (placeholder == null)
                {
                    placeholder = new AnimationClip { name = UnitAnimatorNames.PlaceholderClipName(state) };
                    AssetDatabase.CreateAsset(placeholder, placeholderPath);
                }
                var existing = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == state);
                (existing ?? machine.AddState(state)).motion = placeholder;
            }
            machine.defaultState = machine.states.Select(s => s.state).First(s => s.name == UnitAnimatorNames.Idle);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // 원본 번호 그대로 f##.png - 원본 폴더에 없는 옛 프레임(이전 가져오기 잔재 등)은 지운다.
        private static Dictionary<int, Sprite> CopyFrames(string[] sourceFrames, string folder, out float headWidthUnits)
        {
            var (pivot, ppu, headWidth) = MeasureFirstFrame(sourceFrames[0]);
            headWidthUnits = headWidth / ppu;
            var keep = new HashSet<string>();
            for (var i = 0; i < sourceFrames.Length; i++)
            {
                var dest = $"{folder}/f{i + 1:00}.png";
                keep.Add(dest);
                File.Copy(sourceFrames[i], dest, true);
                AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceSynchronousImport);
                ApplySpriteSettings(dest, pivot, ppu);
            }
            foreach (var stale in Directory.GetFiles(folder, "*.png").Select(p => p.Replace('\\', '/')))
                if (!keep.Contains(stale)) AssetDatabase.DeleteAsset(stale);

            var sprites = new Dictionary<int, Sprite>();
            for (var i = 0; i < sourceFrames.Length; i++)
                sprites[i + 1] = AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}/f{i + 1:00}.png");
            return sprites;
        }

        private static AnimationClip BuildClip(string path, Dictionary<int, Sprite> sprites, UnitClipTimeline timeline, bool loop)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            clip.frameRate = FrameRate;
            var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding,
                timeline.Keys.Select(k => new ObjectReferenceKeyframe { time = k.Time, value = sprites[k.SourceFrame] }).ToArray());

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, timeline.HitTime >= 0f
                ? new[] { new AnimationEvent { functionName = UnitAnimatorNames.HitEvent, time = timeline.HitTime } }
                : Array.Empty<AnimationEvent>());
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorOverrideController GetOrCreateOverride(string unitKind, AnimatorController baseController)
        {
            var path = OverridePath(unitKind);
            var aoc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (aoc != null) return aoc;
            aoc = new AnimatorOverrideController(baseController);
            AssetDatabase.CreateAsset(aoc, path);
            return aoc;
        }

        private static void RegisterInLibrary(UnitAnimExportRequest req, AnimatorOverrideController aoc)
        {
            var library = LoadOrCreateLibrary();
            var unitKind = req.UnitKind;
            var existing = library.FindEntry(unitKind);
            var facings = existing?.Facings ?? default;
            // 기본 클립을 내보낼 때만 그 상태의 그림 방향을 바꾸고, 나머지 상태 값은 그대로 옮겨 담는다.
            if (!UnitAnimatorNames.IsDirectional(req.Action)) facings = WithFacing(facings, UnitAnimatorNames.AnimStateOf(req.Action), req.Facing);
            // 그림·방향만 바꾼다 - 투사체 그림(설계 128)·아이콘·그림 대체 도형(설계 130)은 라이브러리가 그대로 둔다(EditMode 테스트로 확인).
            library.SetArt(unitKind, aoc, facings);
            EditorUtility.SetDirty(library);
        }

        private static UnitArtFacings WithFacing(UnitArtFacings facings, UnitAnimState state, UnitArtFacing facing) => state switch
        {
            UnitAnimState.Walk => new UnitArtFacings(facings.Idle, facing, facings.Attack, facings.Run),
            UnitAnimState.Run => new UnitArtFacings(facings.Idle, facings.Walk, facings.Attack, facing),
            UnitAnimState.Attack => new UnitArtFacings(facings.Idle, facings.Walk, facing, facings.Run),
            _ => new UnitArtFacings(facing, facings.Walk, facings.Attack, facings.Run),
        };

        // 정본이 Unity로 넘어간 뒤에도 "어느 시안에서 왔나"를 찾을 수 있게 채택 당시 근거를 남긴다(§5.2).
        private static void WriteRecord(string folder, UnitAnimExportRequest req, UnitClipTimeline timeline)
        {
            var lines = new[]
            {
                "# 채택 내보내기 기록(설계 126 §5.2) - 재생 구성의 정본은 이 폴더의 .anim, 아래는 채택 당시 근거",
                $"exported: {DateTime.Now:yyyy-MM-dd HH:mm}",
                $"source: ArtSource/UnitAnim/{req.SourceFolder}",
                $"timing: {Path.GetFileName(req.TimingFile)}",
                $"hit: {(req.HitSourceFrame > 0 ? req.HitSourceFrame.ToString() : "-")}",
                $"facing: {(UnitAnimatorNames.IsDirectional(req.Action) ? "-" : req.Facing.ToString())}",
                $"length: {timeline.Length:0.000}",
            };
            var path = $"{folder}/{ExportRecordName}";
            File.WriteAllLines(path, lines);
            AssetDatabase.ImportAsset(path);
        }

        // 클립마다 첫 프레임 몸 높이를 1유닛으로 맞추므로 몸 높이는 항상 같다 - 대신 머리 폭(유닛 환산)을 같은 캐릭터 대기 클립과 비교해
        // 첫 프레임이 서 있는 자세가 아니어서 크기가 잘못 잡힌 경우를 드러낸다(§5.5).
        private static string CheckScale(UnitAnimExportRequest req, float headWidthUnits)
        {
            if (req.Action == UnitAnimatorNames.Idle) return null;
            var idleFirst = $"{ClipFolder(req.UnitKind, UnitAnimatorNames.Idle)}/f01.png";
            if (!File.Exists(idleFirst)) return null;
            var (_, idlePpu, idleHead) = MeasureFirstFrame(idleFirst);
            var idleHeadUnits = idleHead / idlePpu;
            var diff = Mathf.Abs(headWidthUnits / idleHeadUnits - 1f);
            return diff > ScaleTolerance
                ? $"머리 폭이 대기 클립과 {diff:P0} 다르다 - 첫 프레임이 서 있는 자세인지 확인(대기 {idleHeadUnits:0.000}, 이번 {headWidthUnits:0.000} 유닛)"
                : null;
        }

        // 무기를 뺀 몸("머리 위~발")으로 크기·피벗을 맞춘다(설계 123 이후 규칙, 설계 126에서 옛 가져오기 메뉴로부터 옮김) - 전체 그림 영역으로 맞추면
        // 칼끝이 발보다 아래로 내려온 클립(검사 대기)만 몸이 작게·위로 치우쳐 나와 대기↔이동 전환 때 크기가 바뀌어 보였다(기획 122 §7.1).
        // 발 = 캐릭터 폭 가운데 35~75% 세로 띠의 최저점, 가로 피벗 = 머리(위 40%) 폭의 중심, 세로 피벗 = 몸 가운데.
        private static (Vector2 pivot, float ppu, float headWidth) MeasureFirstFrame(string path)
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
                if (maxX < 0) return (new Vector2(0.5f, 0.5f), h, w);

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
                return (pivot, bodyHeight, headR - headL + 1);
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

        internal static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
