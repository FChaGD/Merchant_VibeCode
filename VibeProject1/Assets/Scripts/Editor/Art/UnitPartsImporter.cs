using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// 파츠 애니메이션 가져오기(설계 153 §6.4) - ArtSource 리그 스크립트가 만든 묶음 JSON(parts/&lt;묶음&gt;.json)을 Unity 에셋으로 만든다.
    /// 종류별: 파츠 그림·파츠 프리팹(루트 Animator·SortingGroup·Hit 수신자)·대기 클립(묶음 공용 대기를 종류별 길이로)·파츠 Override, 묶음별: 달리기·공격 클립.
    /// 마지막에 라이브러리 파츠 칸을 채운다. 다시 실행해도 같은 경로를 덮어써 GUID가 유지된다(get-or-create).
    /// 공격 타이밍이 같은 종류 프레임 공격과 다르면 그 묶음은 아무 에셋도 쓰지 않는다(설계 153 §3.3 - 방식을 바꿔도 판정 불변).
    /// 공격 클립은 묶음 공용이고 이미 등록된 종류는 에셋을 덮어쓰는 순간 게임에 반영되므로, 쓰기 전에 묶음 전체를 검사한다.
    /// 포즈의 정본은 JSON이다 - Animation 창에서 고친 값은 다음 가져오기 때 덮어쓴다.
    /// </summary>
    public static class UnitPartsImporter
    {
        public const string PartsFolderName = "Parts";
        public const string SharedClipRoot = UnitAnimationExporter.OutputRoot + "/_PartsClips";
        private const string FlashMaterialPath = UnitAnimationExporter.OutputRoot + "/SpriteFlash.mat";
        private const string RestSuffix = "_rest";
        private const string GfxName = "gfx";

#pragma warning disable 0649 // JsonUtility가 채운다
        [Serializable] private sealed class Sheet { public string group; public Rig[] rigs; public Clip[] clips; }
        [Serializable] private sealed class Rig { public string kind, dir; public float ppu, idleLength; public Node[] nodes; }
        [Serializable] private sealed class Node { public string name, parent, tex; public float x, y, px, py, align, ppu; } // ppu 0 = 리그 값
        [Serializable] private sealed class Clip { public string name, slot; public string[] kinds; public bool loop, step; public float length, hit; public Key[] keys; }
        [Serializable] private sealed class Key { public float t; public Pose[] nodes; }
        [Serializable] private sealed class Pose { public string name; public float x, y, r, sx, sy, z, on; }
#pragma warning restore 0649

        private static string SourceDir => Path.Combine(UnitAnimTimingFile.RootPath, "parts");

        public static string PartsFolder(string kind) => $"{UnitAnimationExporter.OutputRoot}/{kind}/{PartsFolderName}";
        public static string PrefabPath(string kind) => $"{PartsFolder(kind)}/{kind}_Parts.prefab";
        private static string OverridePath(string kind) => $"{PartsFolder(kind)}/{kind}_Parts.overrideController";
        private static string IdleClipPath(string kind) => $"{PartsFolder(kind)}/{kind}_Parts_Idle.anim";
        private static string SharedClipPath(string group, string clip) => $"{SharedClipRoot}/{group}/{group}_{clip}.anim";

        [MenuItem("Tools/Game/Art/Import Unit Parts")]
        public static void ImportAll()
        {
            if (!Directory.Exists(SourceDir))
            {
                Debug.LogError($"[파츠 가져오기] 원본 폴더 없음: {SourceDir}");
                return;
            }
            var library = UnitAnimationExporter.LoadLibrary();
            if (library == null)
            {
                Debug.LogError("[파츠 가져오기] 라이브러리 에셋 없음");
                return;
            }
            var imported = new List<string>();
            foreach (var file in Directory.GetFiles(SourceDir, "*.json").OrderBy(f => f, StringComparer.Ordinal))
                imported.AddRange(ImportSheet(file, library));
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            // 파츠 그림이 바뀌면 아틀라스 목록도 바뀐다 - 빌드 직전 자동 갱신(설계 151 §6.3)도 있지만 미리보기·Play에서 바로 맞게.
            foreach (var kind in imported) UnitAtlasBuilder.UpdateKind(kind);
            Debug.Log($"[파츠 가져오기] 완료: {string.Join(", ", imported)}");
        }

        private static IEnumerable<string> ImportSheet(string file, UnitAnimatorLibrary library)
        {
            var sheet = JsonUtility.FromJson<Sheet>(File.ReadAllText(file));
            var mismatches = sheet.rigs.Select(r => AttackMismatch(sheet, r, library)).Where(m => m != null).ToArray();
            if (mismatches.Length > 0)
            {
                Debug.LogError($"[파츠 가져오기] {string.Join(" / ", mismatches)} - {sheet.group} 묶음은 가져오지 않는다. 기존 에셋은 그대로다(설계 153 §3.3).");
                yield break;
            }
            // 상태 목록이 늘면(설계 154 달리기) 공용 컨트롤러에도 칸이 있어야 Override에 넣을 수 있다 - 내보내기와 같은 get-or-create를 쓴다.
            RuntimeAnimatorController baseController = UnitAnimationExporter.GetOrCreateBaseController();
            var material = AssetDatabase.LoadAssetAtPath<Material>(FlashMaterialPath);
            EnsureFolder($"{SharedClipRoot}/{sheet.group}");

            var idle = sheet.clips.FirstOrDefault(c => c.slot == UnitAnimatorNames.Idle);
            if (idle == null)
            {
                Debug.LogError($"[파츠 가져오기] {sheet.group}: 대기(Idle) 클립 없음");
                yield break;
            }

            // 묶음 공용 클립(대기 제외) - 그 클립을 쓰는 첫 종류의 노드 경로로 만든다. 같은 묶음 리그는 노드 이름·부모가 같아야 한다.
            var shared = new Dictionary<Clip, AnimationClip>();
            foreach (var clip in sheet.clips.Where(c => c != idle))
            {
                var rigs = RigsOf(sheet, clip).ToArray();
                if (rigs.Length == 0) continue;
                shared[clip] = BuildClip(SharedClipPath(sheet.group, clip.name), rigs[0], clip, clip.keys.Select(k => k.t).ToArray(), clip.length);
            }

            foreach (var rig in sheet.rigs)
            {
                EnsureFolder(PartsFolder(rig.kind));
                foreach (var clip in sheet.clips.Where(c => RigsOf(sheet, c).Contains(rig))) WarnMissingNodes(rig, clip, clip == idle ? sheet : null);

                var times = UnitPartsImportRules.ScaleKeys(idle.keys.Select(k => k.t).ToArray(), idle.length, rig.idleLength);
                var idleClip = BuildClip(IdleClipPath(rig.kind), rig, idle, times, rig.idleLength);
                var walk = ClipFor(sheet, shared, rig, UnitAnimatorNames.Walk);
                var run = ClipFor(sheet, shared, rig, UnitAnimatorNames.Run);
                var attack = ClipFor(sheet, shared, rig, UnitAnimatorNames.Attack);
                var overrides = BuildOverride(rig.kind, baseController, idleClip, walk, run, attack);
                var prefab = BuildPrefab(rig, idle.keys[0], overrides, material);
                library.SetParts(rig.kind, prefab, overrides);
                yield return rig.kind;
            }
        }

        // 같은 종류 프레임 공격과 타이밍이 다르면 설명, 같거나 비교할 프레임·공격 클립이 없으면 null.
        private static string AttackMismatch(Sheet sheet, Rig rig, UnitAnimatorLibrary library)
        {
            var frame = library.FindEntry(rig.kind)?.Front;
            var attack = sheet.clips.FirstOrDefault(c => c.slot == UnitAnimatorNames.Attack && RigsOf(sheet, c).Contains(rig));
            return attack == null || frame == null ? null
                : UnitPartsImportRules.TimingMismatch(rig.kind, UnitAttackTimingReader.Read(frame), attack.hit, attack.length);
        }

        private static IEnumerable<Rig> RigsOf(Sheet sheet, Clip clip) =>
            clip.kinds == null || clip.kinds.Length == 0 ? sheet.rigs : sheet.rigs.Where(r => clip.kinds.Contains(r.kind));

        private static AnimationClip ClipFor(Sheet sheet, Dictionary<Clip, AnimationClip> shared, Rig rig, string slot)
        {
            var clip = sheet.clips.FirstOrDefault(c => c.slot == slot && RigsOf(sheet, c).Contains(rig));
            return clip != null && shared.TryGetValue(clip, out var asset) ? asset : null;
        }

        // 공용 클립이 움직이는 노드가 이 리그에 없으면 그 키는 조용히 버려진다 - 묶음 리그 이름이 어긋난 것이라 경고로 드러낸다.
        // 대기는 묶음 전체가 한 클립을 쓰므로 리그마다 다른 노드(도적1 관절 분리 등)를 합쳐 기록한다 - group을 주면 묶음 안 다른 리그의 노드는 경고하지 않는다.
        private static void WarnMissingNodes(Rig rig, Clip clip, Sheet group = null)
        {
            var names = new HashSet<string>((group != null ? group.rigs : new[] { rig }).SelectMany(r => r.nodes).Select(n => n.name));
            var missing = clip.keys.SelectMany(k => k.nodes).Select(p => p.name).Where(n => !names.Contains(n)).Distinct().ToArray();
            if (missing.Length > 0) Debug.LogWarning($"[파츠 가져오기] {rig.kind}: {clip.name} 클립 노드가 리그에 없음 - {string.Join(", ", missing)}");
        }

        private static void ImportPart(Rig rig, Node node)
        {
            var path = $"{PartsFolder(rig.kind)}/{node.tex}.png";
            File.Copy(Path.Combine(SourceDir, rig.dir, node.tex + ".png"), path, true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.GetSourceTextureWidthAndHeight(out var width, out var height);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = node.ppu > 0f ? node.ppu : rig.ppu;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(node.px / width, 1f - node.py / height);
            settings.spriteMeshType = SpriteMeshType.Tight;
            settings.alphaIsTransparency = true;
            settings.mipmapEnabled = false; // 프레임 그림과 같다 - 게임 표시는 아틀라스 텍스처를 쓴다.
            settings.filterMode = FilterMode.Bilinear;
            settings.wrapMode = TextureWrapMode.Clamp;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        // 관절마다 세 겹 - <이름>_rest(캐릭터별 기본 위치, 클립이 건드리지 않음) / <이름>(클립이 움직인 양) / gfx(그림, 배율·앞뒤 순서·켜짐).
        // gfx의 기본 회전(align)은 캐릭터마다 다른 팔·무기 각도를 맞추는 값이라 클립에 넣지 않는다(시험본과 같음).
        private static GameObject BuildPrefab(Rig rig, Key restKey, AnimatorOverrideController overrides, Material material)
        {
            foreach (var node in rig.nodes.Where(n => !string.IsNullOrEmpty(n.tex)).GroupBy(n => n.tex).Select(g => g.First())) ImportPart(rig, node);

            var top = new GameObject(rig.kind + "_Parts");
            var animator = top.AddComponent<Animator>();
            animator.runtimeAnimatorController = overrides;
            top.AddComponent<SortingGroup>();
            top.AddComponent<UnitAnimationEventReceiver>();
            foreach (var node in rig.nodes)
            {
                var rest = new GameObject(node.name + RestSuffix).transform;
                rest.SetParent(string.IsNullOrEmpty(node.parent) ? top.transform : top.transform.Find(PathOf(rig, node.parent)), false);
                rest.localPosition = new Vector3(node.x, -node.y, 0f);
                var joint = new GameObject(node.name).transform;
                joint.SetParent(rest, false);
                if (string.IsNullOrEmpty(node.tex)) continue;
                var pose = restKey.nodes.FirstOrDefault(p => p.name == node.name);
                var gfx = new GameObject(GfxName).AddComponent<SpriteRenderer>();
                gfx.transform.SetParent(joint, false);
                gfx.transform.localPosition = new Vector3(0f, 0f, pose != null ? Depth(pose) : 0f);
                gfx.transform.localEulerAngles = new Vector3(0f, 0f, -node.align);
                gfx.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{PartsFolder(rig.kind)}/{node.tex}.png");
                gfx.sharedMaterial = material;
                gfx.sortingOrder = pose != null ? SortingOrder(pose) : 0;
                gfx.enabled = pose == null || pose.on > 0.5f;
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(top, PrefabPath(rig.kind));
            UnityEngine.Object.DestroyImmediate(top);
            return prefab;
        }

        private static string PathOf(Rig rig, string name)
        {
            var parent = rig.nodes.First(n => n.name == name).parent;
            var own = name + RestSuffix + "/" + name;
            return string.IsNullOrEmpty(parent) ? own : PathOf(rig, parent) + "/" + own;
        }

        // 깊이가 클수록 앞 - 카메라(-z) 쪽으로 당긴다. 정비창 표시·반투명 합성이 이 값으로 순서를 정한다.
        private static float Depth(Pose pose) => -0.01f * pose.z;

        // 전투 화면의 앞뒤. SortingGroup은 정렬 순서가 같은 파츠를 카메라 거리(z)가 아니라 계층 순서로 그려서, 깊이만으로는 칼집이 머리 위에 나온다.
        private static int SortingOrder(Pose pose) => Mathf.RoundToInt(pose.z * 100f);

        private static AnimationClip BuildClip(string path, Rig rig, Clip source, float[] times, float length)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            clip.frameRate = 60f;

            var names = new HashSet<string>(source.keys.SelectMany(k => k.nodes).Select(p => p.name));
            foreach (var node in rig.nodes.Where(n => names.Contains(n.name)))
            {
                string joint = PathOf(rig, node.name), gfx = joint + "/" + GfxName;
                void Set(string target, Type type, string property, Func<Pose, float> value, bool step)
                {
                    var keys = new List<Keyframe>();
                    for (var i = 0; i < source.keys.Length; i++)
                    {
                        var pose = source.keys[i].nodes.FirstOrDefault(p => p.name == node.name);
                        if (pose != null) keys.Add(new Keyframe(times[i], value(pose), 0f, 0f));
                    }
                    if (keys.Count == 0) return;
                    if (keys[keys.Count - 1].time < length) keys.Add(new Keyframe(length, keys[keys.Count - 1].value, 0f, 0f));
                    var curve = new AnimationCurve(keys.ToArray());
                    if (step)
                        for (var i = 0; i < curve.length; i++)
                        {
                            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
                        }
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(target, type, property), curve);
                }

                Set(joint, typeof(Transform), "m_LocalPosition.x", p => p.x, source.step);
                Set(joint, typeof(Transform), "m_LocalPosition.y", p => -p.y, source.step);
                Set(joint, typeof(Transform), "m_LocalPosition.z", p => 0f, source.step);
                Set(joint, typeof(Transform), "localEulerAnglesRaw.x", p => 0f, source.step);
                Set(joint, typeof(Transform), "localEulerAnglesRaw.y", p => 0f, source.step);
                Set(joint, typeof(Transform), "localEulerAnglesRaw.z", p => -p.r, source.step);
                if (string.IsNullOrEmpty(node.tex)) continue;
                Set(gfx, typeof(Transform), "m_LocalScale.x", p => p.sx, source.step);
                Set(gfx, typeof(Transform), "m_LocalScale.y", p => p.sy, source.step);
                Set(gfx, typeof(Transform), "m_LocalScale.z", p => 1f, source.step);
                Set(gfx, typeof(Transform), "m_LocalPosition.x", p => 0f, true);
                Set(gfx, typeof(Transform), "m_LocalPosition.y", p => 0f, true);
                Set(gfx, typeof(Transform), "m_LocalPosition.z", Depth, true);
                Set(gfx, typeof(SpriteRenderer), "m_SortingOrder", p => SortingOrder(p), true);
                Set(gfx, typeof(SpriteRenderer), "m_Enabled", p => p.on, true);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = source.loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, source.hit <= 0f
                ? Array.Empty<AnimationEvent>()
                : new[] { new AnimationEvent { time = source.hit, functionName = UnitAnimatorNames.HitEvent } });
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorOverrideController BuildOverride(string kind, RuntimeAnimatorController baseController,
            AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip attack)
        {
            var path = OverridePath(kind);
            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (overrides == null)
            {
                overrides = new AnimatorOverrideController(baseController);
                AssetDatabase.CreateAsset(overrides, path);
            }
            overrides.runtimeAnimatorController = baseController;
            // 걷기·달리기는 다른 칸(설계 154). 방향 전용 칸은 비워 둔다(기본 클립 + 반전).
            // null도 그대로 넣어 칸을 비운다 - 다시 가져올 때 JSON에서 빠진 클립이 이전 값으로 남지 않게(뷰가 걷기↔달리기 대체를 한다).
            void Put(string state, AnimationClip clip) => overrides[UnitAnimatorNames.PlaceholderClipName(state)] = clip;
            Put(UnitAnimatorNames.Idle, idle);
            Put(UnitAnimatorNames.Walk, walk);
            Put(UnitAnimatorNames.Run, run);
            Put(UnitAnimatorNames.Attack, attack);
            EditorUtility.SetDirty(overrides);
            return overrides;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
