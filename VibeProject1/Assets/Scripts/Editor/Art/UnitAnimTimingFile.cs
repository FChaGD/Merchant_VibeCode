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
        // 원본 폴더 경로(2026-11-27 변수화). 기본값은 저장소 기준 상대 경로라 커밋으로 공유되고, 원본을 다른 위치에 두는 PC만
        // 에디터 개인 설정으로 덮어쓴다 - 프로젝트 폴더를 옮기거나 원본(에셋2 압축본)을 다른 곳에 풀어도 코드 수정 없이 맞출 수 있다.
        private const string RootOverrideKey = "Game.Art.UnitAnimSourceRoot";

        public static string DefaultRootPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "ArtSource", "UnitAnim"));

        public static string RootPath
        {
            get
            {
                var overridePath = UnityEditor.EditorPrefs.GetString(RootOverrideKey, "");
                return string.IsNullOrEmpty(overridePath) ? DefaultRootPath : overridePath;
            }
        }

        [UnityEditor.MenuItem("Tools/Game/Art/Set Unit Anim Source Folder...")]
        private static void SetRootOverride()
        {
            var picked = UnityEditor.EditorUtility.OpenFolderPanel("유닛 애니메이션 원본 폴더(ArtSource/UnitAnim)", RootPath, "");
            if (string.IsNullOrEmpty(picked)) return;
            UnityEditor.EditorPrefs.SetString(RootOverrideKey, picked);
            Debug.Log("[UnitAnimTimingFile] 원본 폴더 = " + picked);
        }

        [UnityEditor.MenuItem("Tools/Game/Art/Reset Unit Anim Source Folder")]
        private static void ResetRootOverride()
        {
            UnityEditor.EditorPrefs.DeleteKey(RootOverrideKey);
            Debug.Log("[UnitAnimTimingFile] 원본 폴더 = 기본값 " + DefaultRootPath);
        }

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
