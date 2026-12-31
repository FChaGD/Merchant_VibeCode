#if UNITY_EDITOR
using System;
using System.Text;
using UnityEngine;

namespace Game.Core.DebugTools
{
    /// <summary>
    /// 디버깅 전용 - 정탐의 숨은 수치·단계·남은 규칙을 보고 진행 상태를 지운다(기획 175 §3.9, 설계 177 §9). 플레이어에게는 수치를 보이지 않으므로 플레이테스트는 이 창으로 확인한다.
    /// 정탐 중에만 그리고, 펼쳐 둔 채 정탐이 끝나면 초기화 버튼만 남긴다. 접힌 버튼은 날짜 디버그 줄 위의 빈자리, 펼친 창은 대사창 왼쪽 빈자리다.
    /// ProbeCoordinator와 같은 GameObject(Bootstrap 상주)에 붙고 ProbeDebugInstaller가 설치/제거한다.
    /// 걷어낼 때는 Remove 메뉴 → 이 파일·설치기 삭제 → DebugToolsBulkInstaller 두 줄 삭제 → IProbeDebug 삭제.
    /// </summary>
    public class ProbeDebugView : MonoBehaviour
    {
        private const float ToggleWidth = 90f;
        private const float ResetWidth = 100f;
        private const float RowHeight = 26f;
        private const float RowTop = 4f;
        private const float ToggleLeftRatio = 0.31f;
        // 대사창(왼쪽 끝 18%, 세로 14~36%)의 왼쪽 빈자리.
        private const float PanelLeft = 8f;
        private const float PanelRightRatio = 0.175f;
        private const float PanelTopRatio = 0.64f;
        private const float PanelBottomRatio = 0.88f;
        private static readonly string[] StatNames = { "물욕", "정신력", "의지", "신념", "침착함" };   // ProbeStat 순서

        private readonly StringBuilder text = new();
        private IProbeDebug probe;
        private bool expanded;
        private Vector2 scroll;

        private void Awake() => probe = GetComponent<IProbeDebug>();

        private void OnGUI()
        {
            if (GameTime.IsPaused) return; // OnGUI는 메뉴 화면 위에 그려진다
            var director = probe?.Director;
            if (director == null) return;
            var row = new Rect(Screen.width * ToggleLeftRatio, RowTop, ToggleWidth, RowHeight);
            if (!director.IsRunning)
            {
                // 진행 중에는 지울 수 없어 정탐이 끝난 뒤에 보인다. 누르면 사라진다.
                row.width = ResetWidth;
                if (expanded && probe.CanResetLast && GUI.Button(row, "정탐 초기화")) probe.ResetLast();
                return;
            }

            if (GUI.Button(row, expanded ? "정탐 닫기" : "정탐")) expanded = !expanded;
            if (!expanded) return;

            var area = Rect.MinMaxRect(PanelLeft, Screen.height * PanelTopRatio, Screen.width * PanelRightRatio, Screen.height * PanelBottomRatio);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 4f, area.y + 4f, area.width - 8f, area.height - 8f));
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(Describe(director));
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private string Describe(ProbeDirector director)
        {
            var session = director.Session;
            text.Clear();
            text.Append($"{session.Probe.Id} / {session.StageId} / {session.StatementId} ({director.Phase})\n");
            foreach (ProbeStat stat in Enum.GetValues(typeof(ProbeStat))) text.Append($"{StatNames[(int)stat]} {session.StatOf(stat)}  ");
            var reaction = director.LastReaction;
            text.Append($"\n마지막 반응: {(reaction == null ? "없음" : $"{reaction.Action} {reaction.Offer} → {reaction.Node}")}\n남은 규칙:");
            foreach (var rule in session.PendingRules())
            {
                text.Append($"\n  {rule.Id} [{rule.Effect}]");
                foreach (var when in rule.When) text.Append($" {StatNames[(int)when.Stat]}≤{when.AtMost}");
            }
            return text.ToString();
        }
    }
}
#endif
