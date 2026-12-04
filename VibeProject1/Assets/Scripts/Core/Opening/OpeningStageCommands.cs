using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace Game.Core
{
    public enum OpeningVignette { Off, Pulse, Red }

    /// <summary>오프닝 연출 명령을 받는 쪽(설계 141 §5.3·§5.4·§5.6) - Hub 오프닝 화면 묶음.</summary>
    public interface IOpeningStageTarget
    {
        void SetVignette(OpeningVignette mode);
        /// <summary>배경을 바꾼다. 페이드가 끝나면 onDone(0초면 즉시).</summary>
        void SetBackground(string key, float fadeSeconds, Action onDone);
    }

    public interface IOpeningStageRouter
    {
        void Enter(IOpeningStageTarget target);
        void Exit(IOpeningStageTarget target);
    }

    /// <summary>오프닝 연출 명령 이름·형식(설계 141). 라우터(등록)와 대본 검증이 같은 표를 읽는다.</summary>
    public static class OpeningStageCommands
    {
        public const string Background = "bg";
        public const string Vignette = "vignette";

        public static bool IsKnown(string name) => name == Background || name == Vignette;

        public static string UsageOf(string name) => name switch
        {
            Background => "<<bg 배경키 [페이드초]>>",
            _ => "<<vignette off|pulse|red>>",
        };

        public static bool IsValid(string name, IReadOnlyList<string> args) => name switch
        {
            Vignette => args.Count == 1 && TryParseVignette(args[0], out _),
            Background => args.Count is 1 or 2 && (args.Count == 1 || float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s >= 0f),
            _ => false,
        };

        public static bool TryParseVignette(string text, out OpeningVignette mode)
        {
            switch (text)
            {
                case "off": mode = OpeningVignette.Off; return true;
                case "pulse": mode = OpeningVignette.Pulse; return true;
                case "red": mode = OpeningVignette.Red; return true;
                default: mode = default; return false;
            }
        }
    }

    /// <summary>
    /// 오프닝 연출 명령 라우터(설계 141) - 무대 명령 라우터(140)와 같은 구조: 실행기에 한 번 등록하고 실행 시점의 대상(오프닝 진행 중 Enter)으로 보낸다.
    /// 대상이 없거나 인자가 틀리면 경고만 하고 대본은 계속한다.
    /// </summary>
    public sealed class OpeningStageCommandRouter : IOpeningStageRouter
    {
        private readonly Action<string> warn;
        private IOpeningStageTarget current;

        public OpeningStageCommandRouter(Action<string> warn) => this.warn = warn ?? (_ => { });

        public void Register(IDialogueCommandRegistry registry)
        {
            registry.AddCommand(OpeningStageCommands.Vignette, (Action<string>)Vignette);
            registry.AddCommand(OpeningStageCommands.Background, (Func<string, float, IEnumerator>)Background);
        }

        public void Enter(IOpeningStageTarget target) => current = target;

        public void Exit(IOpeningStageTarget target)
        {
            if (current == target) current = null;
        }

        public void Vignette(string mode)
        {
            if (!HasTarget(OpeningStageCommands.Vignette)) return;
            if (OpeningStageCommands.TryParseVignette(mode, out var parsed)) current.SetVignette(parsed);
            else warn($"<<vignette {mode}>>: off/pulse/red 중 하나다 - 건너뜀");
        }

        /// <summary>배경 교체(설계 141 §5.4) - 페이드가 끝날 때까지 대본이 기다린다(135 4행: UI 없이 배경만 전환).</summary>
        public IEnumerator Background(string key, float fadeSeconds = 0f)
        {
            if (!HasTarget(OpeningStageCommands.Background)) yield break;
            var done = false;
            current.SetBackground(key, Math.Max(0f, fadeSeconds), () => done = true);
            while (!done) yield return null;
        }

        private bool HasTarget(string name)
        {
            if (current != null) return true;
            warn($"<<{name}>>: 오프닝 화면이 없다 - 건너뜀");
            return false;
        }
    }
}
