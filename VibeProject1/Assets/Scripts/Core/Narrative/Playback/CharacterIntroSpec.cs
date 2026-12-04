using System.Globalization;
using UnityEngine;

namespace Game.Core
{
    /// <summary>등장 연출 필터 - 흑백 정도와 곱할 색(설계 140 §6, 흑백·단색 혼합 UI 셰이더 하나로 그린다).</summary>
    public readonly struct CharacterIntroFilter
    {
        public float GrayAmount { get; }
        public Color Tint { get; }

        public CharacterIntroFilter(float grayAmount, Color tint)
        {
            GrayAmount = grayAmount;
            Tint = tint;
        }
    }

    /// <summary>
    /// 인물 등장 연출 데이터 해석(설계 140 §6). 임포터(작성 오류 검사)와 연출 화면(실행)이 같은 해석을 쓴다.
    /// IntroCrop = 상체 확대 영역 "x,y,w,h"(그림 비율 좌표, 왼쪽 아래 기준, 빈칸 = 위쪽 절반 가운데). IntroFilter = Gray | Tint:#RRGGBB(빈칸 = Gray).
    /// </summary>
    public static class CharacterIntroSpec
    {
        public const string Gray = "Gray";
        public const string TintPrefix = "Tint:";
        public static readonly Rect DefaultCrop = new(0.2f, 0.55f, 0.6f, 0.4f);

        public static bool TryParseCrop(string text, out Rect crop)
        {
            crop = DefaultCrop;
            if (string.IsNullOrWhiteSpace(text)) return true;
            var parts = text.Split(',');
            if (parts.Length != 4) return false;
            var v = new float[4];
            for (var i = 0; i < 4; i++)
            {
                if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])) return false;
            }
            if (v[0] < 0f || v[1] < 0f || v[2] <= 0f || v[3] <= 0f || v[0] + v[2] > 1f + 1e-4f || v[1] + v[3] > 1f + 1e-4f) return false;
            crop = new Rect(v[0], v[1], v[2], v[3]);
            return true;
        }

        public static bool TryParseFilter(string text, out CharacterIntroFilter filter)
        {
            filter = new CharacterIntroFilter(1f, Color.white);
            if (string.IsNullOrWhiteSpace(text) || text.Trim() == Gray) return true;
            var t = text.Trim();
            if (!t.StartsWith(TintPrefix) || !ColorUtility.TryParseHtmlString(t.Substring(TintPrefix.Length).Trim(), out var color)) return false;
            filter = new CharacterIntroFilter(1f, color);
            return true;
        }
    }
}
