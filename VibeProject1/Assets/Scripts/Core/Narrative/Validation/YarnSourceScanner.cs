using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Game.Core
{
    public sealed class YarnScriptLine
    {
        public int LineNumber;
        /// <summary>앞쪽 공백 수 - 선택지 묶음(같은 들여쓰기의 연속 선택지)과 선택지 본문(더 깊은 줄)을 가른다.</summary>
        public int Indent;
        public string SpeakerId = string.Empty;
        public string Text = string.Empty;
        public List<string> Tags = new();
        public bool IsOption;
        public bool IsCommand;
        public string CommandName = string.Empty;
        /// <summary>명령 인자(공백 구분, 큰따옴표로 묶은 문구는 하나) - 이벤트 효과 명령 검사(설계 89 §5.1)용.</summary>
        public List<string> CommandArgs = new();
    }

    public sealed class YarnScriptNode
    {
        public string Title = string.Empty;
        public List<YarnScriptLine> Lines = new();
    }

    /// <summary>
    /// .yarn 텍스트를 노드·줄 구조로 읽는 가벼운 스캐너(설계 87 §9). Yarn 컴파일러에 의존하지 않아 EditMode 콘텐츠 검증(화자·태그·명령 규칙)을
    /// Game.Core 테스트에서 돌릴 수 있다. 문법 전체가 아니라 검증에 필요한 것만 본다: 노드 제목, 들여쓰기, 화자 접두(`id:`), `#태그`, 선택지(`->`),
    /// 명령(`<<x 인자...>>`, 인자는 공백 구분, 큰따옴표로 묶은 문구는 인자 하나 - Yarn 실행기와 같게). 선택지 줄의 `<<if ...>>`는 조건이라 명령으로 세지 않는다.
    /// </summary>
    public static class YarnSourceScanner
    {
        private static readonly Regex CommandPart = new("\"([^\"]*)\"|\\S+");

        public static List<YarnScriptNode> Scan(string source)
        {
            var nodes = new List<YarnScriptNode>();
            if (string.IsNullOrEmpty(source)) return nodes;

            YarnScriptNode current = null;
            var inBody = false;
            var rawLines = source.Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < rawLines.Length; i++)
            {
                var raw = rawLines[i];
                var line = raw.Trim();
                if (!inBody)
                {
                    if (line.StartsWith("title:", StringComparison.Ordinal))
                    {
                        current = new YarnScriptNode { Title = line.Substring(6).Trim() };
                    }
                    else if (line == "---" && current != null)
                    {
                        inBody = true;
                    }
                    continue;
                }

                if (line == "===")
                {
                    nodes.Add(current);
                    current = null;
                    inBody = false;
                    continue;
                }
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;

                var parsed = ParseLine(line, i + 1);
                parsed.Indent = CountIndent(raw);
                current.Lines.Add(parsed);
            }
            return nodes;
        }

        // 탭은 공백 4칸으로 센다(Yarn 편집기 기본).
        private static int CountIndent(string raw)
        {
            var indent = 0;
            foreach (var c in raw)
            {
                if (c == ' ') indent++;
                else if (c == '\t') indent += 4;
                else break;
            }
            return indent;
        }

        private static YarnScriptLine ParseLine(string line, int lineNumber)
        {
            var result = new YarnScriptLine { LineNumber = lineNumber };

            if (line.StartsWith("->", StringComparison.Ordinal))
            {
                result.IsOption = true;
                line = line.Substring(2).Trim();
            }
            else if (line.StartsWith("<<", StringComparison.Ordinal))
            {
                result.IsCommand = true;
                var end = line.IndexOf(">>", StringComparison.Ordinal);
                var body = (end > 2 ? line.Substring(2, end - 2) : line.Substring(2)).Trim();
                var parts = CommandPart.Matches(body);
                result.CommandName = parts.Count > 0 ? parts[0].Value : string.Empty;
                for (var p = 1; p < parts.Count; p++) result.CommandArgs.Add(parts[p].Groups[1].Success ? parts[p].Groups[1].Value : parts[p].Value);
                return result;
            }

            var hash = line.IndexOf('#');
            var content = hash >= 0 ? line.Substring(0, hash) : line;
            if (hash >= 0)
            {
                foreach (var part in line.Substring(hash).Split('#'))
                {
                    var tag = part.Trim();
                    if (tag.Length > 0) result.Tags.Add(tag);
                }
            }

            // 선택지의 조건(`<<if ...>>`)은 본문에서 뗀다.
            var condition = content.IndexOf("<<", StringComparison.Ordinal);
            if (condition >= 0) content = content.Substring(0, condition);
            content = content.Trim();

            if (!result.IsOption)
            {
                var colon = content.IndexOf(':');
                if (colon > 0 && content.Substring(0, colon).IndexOf(' ') < 0)
                {
                    result.SpeakerId = content.Substring(0, colon).Trim();
                    content = content.Substring(colon + 1).Trim();
                }
            }
            result.Text = content;
            return result;
        }
    }
}
