using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>반응 노드에서 선택지에 따라 결과를 정하는 대본 명령(설계 177 §2.4). 등록과 대본 검사가 같은 이름을 쓴다.</summary>
    public static class ProbeCommands
    {
        public const string Lower = "probe_lower";
        public const string Accept = "probe_accept";

        public static bool IsKnown(string name) => name is Lower or Accept;

        public static bool IsValid(string name, IReadOnlyList<string> args)
            => name == Accept ? args.Count == 0 : args.Count == 1 && int.TryParse(args[0], out var value) && value >= 0;

        public static void Register(IDialogueCommandRegistry registry, Func<ProbeDirector> director)
        {
            registry.AddCommand(Lower, (Action<int>)(amount => director()?.LowerFromScript(amount)));
            registry.AddCommand(Accept, (Action)(() => director()?.AcceptFromScript()));
        }
    }
}
