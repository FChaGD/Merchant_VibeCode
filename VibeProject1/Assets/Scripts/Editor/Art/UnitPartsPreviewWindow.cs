using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// 파츠 애니메이션 확인 창(설계 153 §6.6) - 한 종류의 프레임 방식과 파츠 방식을 대기·걷기·달리기·공격 줄로(설계 154에서 걷기 추가) 나란히 재생한다(기획 152 §6, 6종을 하나씩 확인).
    /// 라이브러리의 두 Override를 그대로 읽어 게임이 쓰는 클립과 같다. 그림 방식 설정(Frames/Parts)과 무관하게 둘 다 보여 준다.
    /// 공격 칸은 게임처럼 한 번 재생 뒤 대기로 넘어가고, 두 칸이 동시에 시작해 타격 시점을 맞대 볼 수 있다.
    /// 파츠 공격 칸에는 공격 궤적(설계 155)을 겹쳐 그린다 - 클립에 넣지 않고 게임처럼 따로 둔 그림 오브젝트를 타격 시점부터 같은 박자(UnitAttackEffectPlayback)로 바꾼다.
    /// 프레임 칸은 그림에 궤적이 이미 있어 겹치지 않는다.
    /// </summary>
    public sealed class UnitPartsPreviewWindow : EditorWindow
    {
        private const float AttackRest = 0.7f;
        private static readonly string[] States = { UnitAnimatorNames.Idle, UnitAnimatorNames.Walk, UnitAnimatorNames.Run, UnitAnimatorNames.Attack };
        private static readonly string[] RowLabels = { "대기", "걷기", "달리기", "공격" };
        private const int AttackRow = 3;
        private static readonly string[] ColumnLabels = { "프레임(현행)", "파츠" };

        private PreviewRenderUtility preview;
        private string[] kinds = Array.Empty<string>();
        private int kindIndex;
        private GameObject frameActor, partsActor, partsPrefab;
        private SpriteRenderer effectActor;
        private System.Collections.Generic.IReadOnlyList<Sprite> effectSprites = Array.Empty<Sprite>();
        private float partsHit;
        private readonly AnimationClip[,] clips = new AnimationClip[2, States.Length];
        private readonly ObjectReferenceKeyframe[][] frames = new ObjectReferenceKeyframe[States.Length][];
        private float playTime;
        private double lastTick;
        private bool paused;
        private float speed = 1f;
        private Color background = new(0.43f, 0.51f, 0.43f);
        private string missing;

        [MenuItem("Tools/Game/Art/Unit Parts Preview")]
        public static void Open() => GetWindow<UnitPartsPreviewWindow>("유닛 파츠 미리보기").Show();

        private void OnEnable()
        {
            lastTick = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            Release();
        }

        private void Release()
        {
            preview?.Cleanup(); // AddSingleGO로 넣은 오브젝트도 함께 지운다
            preview = null;
            frameActor = partsActor = null;
            effectActor = null;
        }

        // 에디터 전용 창이라 매 업데이트마다 다시 그린다(게임 런타임의 폴링 금지 규칙과 무관).
        private void Tick()
        {
            var now = EditorApplication.timeSinceStartup;
            if (!paused) playTime += (float)(now - lastTick) * speed;
            lastTick = now;
            Repaint();
        }

        private UnitAnimatorLibrary.Entry SelectedEntry()
        {
            var library = UnitAnimationExporter.LoadLibrary();
            if (library == null) return null;
            kinds = library.Entries.Where(e => e != null && e.Front != null).Select(e => e.UnitKind).ToArray();
            if (kinds.Length == 0) return null;
            kindIndex = Mathf.Clamp(kindIndex, 0, kinds.Length - 1);
            return library.FindEntry(kinds[kindIndex]);
        }

        private bool EnsurePreview(UnitAnimatorLibrary.Entry entry)
        {
            // 창을 연 채로 파츠를 다시 가져오면 프리팹 노드 구성이 바뀌어 복제본과 자식 짝이 어긋난다 - 그때는 복제본을 새로 만든다.
            if (preview != null && partsActor != null && partsPrefab != null && !SameShape(partsActor.transform, partsPrefab.transform)) Release();
            if (preview != null) return missing == null;
            missing = null;
            preview = new PreviewRenderUtility();
            preview.camera.orthographic = true;
            preview.camera.nearClipPlane = 0.1f;
            preview.camera.farClipPlane = 20f;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;

            var renderer = new GameObject("Frames").AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            frameActor = renderer.gameObject;
            preview.AddSingleGO(frameActor);
            for (var i = 0; i < States.Length; i++)
            {
                clips[0, i] = ClipOf(entry.Front, States[i]);
                frames[i] = clips[0, i] == null ? null
                    : AnimationUtility.GetObjectReferenceCurve(clips[0, i], AnimationUtility.GetObjectReferenceCurveBindings(clips[0, i])[0]);
            }

            partsPrefab = entry.PartsRig;
            if (partsPrefab == null || entry.Parts == null)
            {
                missing = $"{entry.UnitKind}: 파츠가 없습니다. Tools > Game > Art > Import Unit Parts를 먼저 실행하세요.";
                return false;
            }
            partsActor = Instantiate(partsPrefab);
            preview.AddSingleGO(partsActor);
            // 게임의 이펙트 뷰와 같은 자리·크기 - 파츠 루트(=게임의 그림 노드) 위치에 배율 1, 파츠보다 앞에 그린다.
            effectActor = new GameObject("AttackEffect").AddComponent<SpriteRenderer>();
            effectActor.sharedMaterial = renderer.sharedMaterial;
            effectActor.sortingOrder = short.MaxValue;
            preview.AddSingleGO(effectActor.gameObject);
            effectSprites = entry.AttackEffectSprites;
            partsHit = UnitAttackTimingReader.Read(entry.Parts).HitDelay;
            for (var i = 0; i < States.Length; i++) clips[1, i] = ClipOf(entry.Parts, States[i]);
            return true;
        }

        private static AnimationClip ClipOf(AnimatorOverrideController controller, string state) =>
            controller[UnitAnimatorNames.PlaceholderClipName(state)] is var clip && clip != null && clip.name != UnitAnimatorNames.PlaceholderClipName(state) ? clip : null;

        private void OnGUI()
        {
            var entry = SelectedEntry();
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var next = EditorGUILayout.Popup(kindIndex, kinds, EditorStyles.toolbarPopup, GUILayout.Width(120f));
                // 바뀐 이벤트 안에서 아래 EnsurePreview가 바로 다시 만들므로, 이전 종류로 만들지 않게 항목을 다시 읽는다.
                if (next != kindIndex) { kindIndex = next; Release(); playTime = 0f; entry = SelectedEntry(); }
                if (GUILayout.Button(paused ? "재생" : "정지", EditorStyles.toolbarButton, GUILayout.Width(50f))) paused = !paused;
                if (GUILayout.Button("한 프레임(1/60초)", EditorStyles.toolbarButton, GUILayout.Width(120f))) { paused = true; playTime += 1f / 60f; }
                if (GUILayout.Button("처음부터", EditorStyles.toolbarButton, GUILayout.Width(60f))) playTime = 0f;
                GUILayout.Label("속도", GUILayout.Width(30f));
                speed = GUILayout.HorizontalSlider(speed, 0.1f, 2f, GUILayout.Width(120f));
                GUILayout.Label(speed.ToString("0.00") + "x", GUILayout.Width(45f));
                background = EditorGUILayout.ColorField(background, GUILayout.Width(60f));
                if (GUILayout.Button("다시 읽기", EditorStyles.toolbarButton, GUILayout.Width(60f))) Release();
            }
            if (entry == null)
            {
                EditorGUILayout.HelpBox("유닛 애니메이션 라이브러리에 그림이 있는 종류가 없습니다.", MessageType.Info);
                return;
            }
            if (!EnsurePreview(entry))
            {
                EditorGUILayout.HelpBox(missing, MessageType.Info);
                return;
            }

            const float top = 44f;
            float cellW = position.width / 2f, cellH = (position.height - top) / States.Length;
            for (var c = 0; c < 2; c++) GUI.Label(new Rect(c * cellW, 22f, cellW, 20f), ColumnLabels[c], EditorStyles.centeredGreyMiniLabel);
            var longestAttack = Mathf.Max(Length(0, AttackRow), Length(1, AttackRow));
            for (var row = 0; row < States.Length; row++)
            {
                for (var c = 0; c < 2; c++)
                {
                    var shown = row;
                    var time = Mathf.Repeat(playTime, Mathf.Max(Length(c, row), 0.01f));
                    if (row == AttackRow)
                    {
                        // 공격은 두 칸이 동시에 시작하고, 먼저 끝난 칸은 대기로 넘어간다.
                        var phase = Mathf.Repeat(playTime, longestAttack + AttackRest);
                        shown = phase < Length(c, AttackRow) ? AttackRow : 0;
                        time = shown == AttackRow ? phase : Mathf.Repeat(phase - Length(c, AttackRow), Mathf.Max(Length(c, 0), 0.01f));
                    }
                    DrawCell(new Rect(c * cellW + 1f, top + row * cellH, cellW - 2f, cellH - 2f), c, shown, time);
                }
                GUI.Label(new Rect(8f, top + row * cellH + 4f, 100f, 20f), RowLabels[row], EditorStyles.whiteBoldLabel);
            }
            var hit = UnitAttackTimingReader.Read(entry.Front);
            GUI.Label(new Rect(8f, position.height - 20f, position.width, 20f), $"공격 타격 {hit.HitDelay:0.000}초 / 길이 {hit.Duration:0.000}초(두 방식 같음 - 가져오기가 검사)", EditorStyles.miniLabel);
        }

        private float Length(int column, int state) => clips[column, state] != null ? clips[column, state].length : 0f;

        private static bool SameShape(Transform a, Transform b)
        {
            if (a.childCount != b.childCount) return false;
            for (var i = 0; i < a.childCount; i++)
                if (a.GetChild(i).name != b.GetChild(i).name || !SameShape(a.GetChild(i), b.GetChild(i))) return false;
            return true;
        }

        // 클립이 건드리지 않는 값이 이전 클립 값으로 남지 않게 프리팹 값으로 되돌린다 - 게임에서는 Animator의 Write Defaults가 맡는다.
        private static void ResetPose(Transform target, Transform source)
        {
            target.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            target.localScale = source.localScale;
            if (target.TryGetComponent(out SpriteRenderer renderer)) renderer.enabled = source.GetComponent<SpriteRenderer>().enabled;
            for (var i = 0; i < target.childCount; i++) ResetPose(target.GetChild(i), source.GetChild(i));
        }

        private void DrawCell(Rect rect, int column, int state, float time)
        {
            if (Event.current.type != EventType.Repaint || rect.width < 8f || rect.height < 8f) return;
            frameActor.SetActive(column == 0);
            partsActor.SetActive(column == 1);
            var (effectIndex, effectAlpha) = column == 1 && state == AttackRow ? UnitAttackEffectPlayback.Sample(effectSprites.Count, time - partsHit) : (-1, 0f);
            effectActor.gameObject.SetActive(effectIndex >= 0);
            if (effectIndex >= 0)
            {
                effectActor.sprite = effectSprites[effectIndex];
                effectActor.color = new Color(1f, 1f, 1f, effectAlpha);
            }
            if (column == 1)
            {
                ResetPose(partsActor.transform, partsPrefab.transform);
                if (clips[1, state] != null) clips[1, state].SampleAnimation(partsActor, time);
            }
            else if (frames[state] != null)
                frameActor.GetComponent<SpriteRenderer>().sprite = (Sprite)frames[state].Last(k => k.time <= time + 0.0001f).value;

            preview.BeginPreview(rect, GUIStyle.none);
            preview.camera.backgroundColor = background;
            // 궤적까지 들어오는 범위(가로 1.7m·세로 1.64m)를 칸에 맞춘다.
            preview.camera.orthographicSize = Mathf.Max(0.82f, 0.85f * rect.height / rect.width);
            preview.camera.transform.SetPositionAndRotation(new Vector3(0f, -0.05f, -5f), Quaternion.identity);
            preview.Render(true);
            preview.EndAndDrawPreview(rect);
        }
    }
}
