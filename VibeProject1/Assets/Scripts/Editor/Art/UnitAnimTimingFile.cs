using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// ArtSource/UnitAnim 아래 텍스트 파일 공용 해석(설계 123 §5.2). 미리보기 창과 가져오기 메뉴가 같은 타이밍 파일을 읽으므로
    /// 해석 규칙을 한곳에 둔다 - 둘이 다르게 읽으면 창에서 맞춘 타이밍과 게임 화면이 어긋난다.
    /// </summary>
    internal static class UnitAnimTimingFile
    {
        public static string RootPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "ArtSource", "UnitAnim"));

        /// <summary>형식: "클립폴더: 프레임:ms 프레임:ms ..." (프레임 번호 1부터, # 줄은 주석). 결과 초 단위.</summary>
        public static Dictionary<string, List<(int frame, float seconds)>> ReadTiming(string path)
        {
            var result = new Dictionary<string, List<(int frame, float seconds)>>();
            foreach (var (key, value) in ReadKeyValueLines(path))
            {
                var seq = new List<(int frame, float seconds)>();
                foreach (var token in value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = token.Split(':');
                    if (parts.Length == 2 && int.TryParse(parts[0], out var f) &&
                        float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms))
                        seq.Add((f, ms / 1000f));
                }
                if (seq.Count > 0) result[key] = seq;
            }
            return result;
        }

        /// <summary>형식: "키: 값" (# 줄은 주석). 키는 첫 ':' 앞.</summary>
        public static IEnumerable<(string key, string value)> ReadKeyValueLines(string path)
        {
            if (!File.Exists(path)) yield break;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var colon = line.IndexOf(':');
                if (colon <= 0) continue;
                yield return (line.Substring(0, colon).Trim(), line.Substring(colon + 1).Trim());
            }
        }
    }
}
