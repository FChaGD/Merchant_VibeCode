using System.Text.RegularExpressions;

namespace Game.Core
{
    /// <summary>
    /// 대사 강조 서식(기획 135 §5.5, 사용자 결정 2026-12-23) - 대본의 굵게 구간에 글자색을 입힌다. 글꼴에 굵은 자형이 없어 굵기만으로는 구분이 약하다.
    /// 색은 창 바탕(어두운 해설창 / 양피지 말풍선)마다 달라야 해서 대본이 아니라 창이 정한다.
    /// </summary>
    public static class DialogueEmphasis
    {
        /// <summary>대사창 글자 재질의 굵게 두께(글꼴 기본 0.75). 다른 화면의 굵은 글씨가 바뀌지 않게 글꼴 자산이 아니라 대사창 재질에만 쓴다.</summary>
        public const float BoldWeight = 2.2f;

        public const string OnDark = "#7CC8FF";
        public const string OnParchment = "#1F5FA8";
        // 이름 색 green은 순녹색(0,255,0)이라 양피지에서 읽기 어렵다 - 밝은 초록(사용자 결정 2026-12-23)으로 조금만 낮춘다. 대본에는 '#' 색상 코드를 쓸 수 없어(Yarn 줄 태그) 여기서 바꾼다.
        public const string GreenOnParchment = "#12B030";

        private static readonly Regex Bold = new("<b>(.*?)</b>", RegexOptions.Singleline | RegexOptions.Compiled);

        /// <summary>굵게 구간에 강조색을 입힌다. 대본이 색을 직접 지정한 구간은 그 색을 유지한다.</summary>
        public static string Apply(string text, bool onParchment)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var color = onParchment ? OnParchment : OnDark;
            var result = Bold.Replace(text, m => m.Value.Contains("<color=") ? m.Value : $"<b><color={color}>{m.Groups[1].Value}</color></b>");
            return onParchment ? result.Replace("<color=green>", $"<color={GreenOnParchment}>") : result;
        }
    }
}
