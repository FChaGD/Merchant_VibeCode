#if UNITY_EDITOR
using UnityEngine;

namespace Game.Core.DebugTools
{
    /// <summary>
    /// 디버깅 전용 - 기능 해금 모드 전환·키별 강제 해금/잠금(설계 137 §7). 개발 중 기본은 전부 해금이라(결정 1안) 잠김 화면은 여기서 "전부 잠금"으로 확인한다.
    /// 접힌 버튼은 오른쪽 아래, 휴식 이벤트 디버그 줄 바로 위 - 오른쪽 위는 Hub 재화 HUD와 겹친다(2026-12-03 실측). 펼친 창은 버튼 위로 연다.
    /// 펼친 창은 열려 있는 동안 Hub 버튼 열을 가린다 - 필요할 때만 여는 창이라 감수한다. Hub·Field 모두에서 그린다.
    /// UnlockManager와 같은 GameObject(Bootstrap 상주)에 붙고 UnlockDebugInstaller가 설치/제거한다.
    /// 걷어낼 때는 Remove 메뉴 → 이 파일·설치기 삭제 → DebugToolsBulkInstaller 두 줄 삭제.
    /// </summary>
    public class UnlockDebugView : MonoBehaviour
    {
        private const float ToggleWidth = 90f;
        private const float ToggleHeight = 26f;
        private const float Margin = 8f;
        private const float RowGap = 4f;
        private const float PanelWidth = 380f;
        private const float PanelHeight = 420f;

        private UnlockManager manager;
        private bool expanded;
        private Vector2 scroll;

        private void Awake() => manager = GetComponent<UnlockManager>();

        private void OnGUI()
        {
            if (GameTime.IsPaused) return; // OnGUI는 메뉴 화면 위에 그려진다
            if (manager == null) return;
            var toggleTop = Screen.height - Margin - (ToggleHeight + RowGap) * 2f + RowGap;
            var toggle = new Rect(Screen.width - ToggleWidth - Margin, toggleTop, ToggleWidth, ToggleHeight);
            if (GUI.Button(toggle, expanded ? "해금 닫기" : "해금")) expanded = !expanded;
            if (!expanded) return;

            var area = new Rect(Screen.width - PanelWidth - Margin, toggleTop - RowGap - PanelHeight, PanelWidth, PanelHeight);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 6f, area.y + 6f, area.width - 12f, area.height - 12f));
            GUILayout.Label($"모드: {(manager.Mode == UnlockMode.AllUnlocked ? "전부 해금" : "조건 판정")}");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("전부 해금")) manager.SetMode(UnlockMode.AllUnlocked);
            if (GUILayout.Button("전부 잠금(조건 적용)")) manager.SetMode(UnlockMode.Conditional);
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var row in manager.Rows)
            {
                var open = manager.IsUnlocked(row.Key);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{(open ? "●" : "○")} {(string.IsNullOrEmpty(row.Name) ? row.Key : row.Name)}", GUILayout.Width(190f));
                GUILayout.Label(string.IsNullOrEmpty(row.Condition) ? "(조건 미정)" : row.Condition, GUILayout.Width(90f));
                GUI.enabled = manager.Mode == UnlockMode.Conditional;
                if (GUILayout.Button(open ? "잠금" : "해금", GUILayout.Width(50f)))
                {
                    if (open) manager.ForceLock(row.Key);
                    else manager.ForceUnlock(row.Key);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
#endif
