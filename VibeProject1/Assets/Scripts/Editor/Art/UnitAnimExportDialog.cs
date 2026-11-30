using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// 미리보기 창 카툰 칸의 "채택 내보내기" 입력 창(설계 126 §5.2). 클립 폴더·타이밍 파일은 누른 칸에서 정해지고, 여기서는 유닛 종류·동작·타격
    /// 프레임만 받는다. 이미 있는 클립이면 Unity에서 고친 재생 구성이 사라진다는 확인을 거친다 - 채택 뒤 정본은 Unity 클립이기 때문.
    /// </summary>
    public sealed class UnitAnimExportDialog : EditorWindow
    {
        private static readonly string[] Actions = UnitAnimatorNames.States;

        private string sourceFolder;
        private string timingFile;
        private string unitKind = "";
        private int actionIndex;
        private int hitFrame;
        // 기본 클립(Idle·Walk·Attack)의 그림 방향(설계 127·129) - 이미 있는 종류면 라이브러리의 그 상태 값으로 채운다.
        private UnitArtFacing facing;
        // 그림 방향을 마지막으로 맞춘 종류 이름·동작 - 목록 선택이든 직접 입력이든 바뀔 때 한 번만 라이브러리를 본다.
        private string facingSyncedKind;
        private int facingSyncedAction = -1;
        private string[] knownKinds = System.Array.Empty<string>();

        public static void Open(string sourceFolder, string timingFile)
        {
            var dialog = CreateInstance<UnitAnimExportDialog>();
            dialog.titleContent = new GUIContent("채택 내보내기");
            dialog.sourceFolder = sourceFolder;
            dialog.timingFile = timingFile;
            var library = UnitAnimationExporter.LoadLibrary();
            dialog.knownKinds = library != null ? library.Entries.Where(e => e != null).Select(e => e.UnitKind).ToArray() : System.Array.Empty<string>();
            dialog.minSize = dialog.maxSize = new Vector2(380, 230);
            dialog.ShowUtility();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("클립", sourceFolder);
            EditorGUILayout.LabelField("타이밍", Path.GetFileNameWithoutExtension(timingFile));
            EditorGUILayout.Space();

            using (new EditorGUILayout.HorizontalScope())
            {
                unitKind = EditorGUILayout.TextField("유닛 종류", unitKind);
                if (knownKinds.Length > 0)
                {
                    var picked = EditorGUILayout.Popup(-1, knownKinds, GUILayout.Width(90));
                    if (picked >= 0) unitKind = knownKinds[picked];
                }
            }
            EditorGUILayout.LabelField("모습", UnitAnimationExporter.View);
            actionIndex = EditorGUILayout.Popup("동작", actionIndex, Actions);
            SyncFacingWithKind();
            var isAttack = UnitAnimatorNames.IsAttack(Actions[actionIndex]);
            using (new EditorGUI.DisabledScope(!isAttack))
                hitFrame = EditorGUILayout.IntField("타격 프레임(원본 번호)", isAttack ? hitFrame : 0);
            // 방향 전용 클립(_Left·_Right)은 그 방향 그림이라 그림 방향을 받지 않는다.
            using (new EditorGUI.DisabledScope(UnitAnimatorNames.IsDirectional(Actions[actionIndex])))
                facing = (UnitArtFacing)EditorGUILayout.EnumPopup("기본 클립 그림 방향", facing);

            EditorGUILayout.Space();
            if (GUILayout.Button("내보내기")) Export();
        }

        // 검진(2026-11-29) 권장 1 - 목록에서 고를 때만 채우면 이름을 직접 입력한 재내보내기가 기존 그림 방향(궁수 = 왼쪽)을
        // 기본값(정면)으로 조용히 덮어써 반전이 사라졌다. 기존 종류와 이름이 같아지면 입력 방식과 관계없이 저장된 값을 채운다.
        private void SyncFacingWithKind()
        {
            var kind = unitKind.Trim();
            if (kind == facingSyncedKind && actionIndex == facingSyncedAction) return;
            facingSyncedKind = kind;
            facingSyncedAction = actionIndex;
            var library = UnitAnimationExporter.LoadLibrary();
            var entry = library != null ? library.FindEntry(kind) : null;
            facing = entry != null ? entry.Facings.For(UnitAnimatorNames.AnimStateOf(Actions[actionIndex])) : UnitArtFacing.Front;
        }

        private void Export()
        {
            var kind = unitKind.Trim();
            var action = Actions[actionIndex];
            var clipPath = UnitAnimationExporter.ClipAssetPath(kind, action);
            if (File.Exists(clipPath) && !EditorUtility.DisplayDialog("채택 내보내기",
                    $"{clipPath}가 이미 있다.\n다시 내보내면 Unity Animation 창에서 고친 재생 구성(프레임·시간·타격 Event)이 사라진다.", "덮어쓰기", "취소"))
                return;

            var result = UnitAnimationExporter.Export(new UnitAnimExportRequest
            {
                UnitKind = kind, Action = action, SourceFolder = sourceFolder, TimingFile = timingFile,
                HitSourceFrame = UnitAnimatorNames.IsAttack(action) ? hitFrame : 0,
                Facing = facing,
            });
            if (!result.Ok)
            {
                EditorUtility.DisplayDialog("채택 내보내기 실패", result.Error, "확인");
                return;
            }
            var message = result.ClipPath + (result.ScaleWarning != null ? "\n\n경고: " + result.ScaleWarning : "");
            EditorUtility.DisplayDialog("채택 내보내기 완료", message, "확인");
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<AnimationClip>(result.ClipPath);
            Close();
        }
    }
}
