using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace Game.Core
{
    /// <summary>무대 연출 명령을 받는 쪽 - 현재 대본을 표시 중인 무대(StagedDialogueView).</summary>
    public interface IDialogueStageCommandTarget
    {
        void Stand(DialogueSide side, string speakerId, float brightnessPercent);
        void Unstand(DialogueSide side);
        void SetFrame(DialogueWindow frame);
        /// <summary>자리 그림 크기(설계 149 §4.3). scale 1 = 원래 크기, seconds 동안 부드럽게 바뀐다(0 = 즉시).</summary>
        void SetScale(DialogueSide side, float scale, float seconds);
    }

    /// <summary>인물 등장 연출 화면(설계 140 §6) - 끝나면(클릭으로 닫힘) onDone.</summary>
    public interface ICharacterIntroPresenter
    {
        bool IsAvailable { get; }
        void Play(string personId, Action onDone);
    }

    /// <summary>씬이 로드될 때 자기 연출 화면을 라우터에 넣는다.</summary>
    public interface IDialogueIntroBinder
    {
        void BindIntro(ICharacterIntroPresenter presenter);
    }

    /// <summary>진행자가 대본 실행 시작·끝에 자기 무대를 넣고 뺀다.</summary>
    public interface IDialogueStageRouter
    {
        void Enter(IDialogueStageCommandTarget target);
        void Exit(IDialogueStageCommandTarget target);
    }

    /// <summary>
    /// 무대 연출 명령 이름·형식(설계 140 §5.2). 효과 명령(EventCommandSpecs)과 달리 대화·이벤트 둘 다에서 쓰고 결과 줄을 만들지 않는다.
    /// 라우터(등록)와 대본 검증이 같은 표를 읽는다.
    /// </summary>
    public static class DialogueStageCommands
    {
        public const string Stand = "stand";
        public const string Unstand = "unstand";
        public const string Intro = "intro";
        public const string Frame = "frame";
        public const string StandScale = "stand_scale";

        public static bool IsKnown(string name) => name == Stand || name == Unstand || name == Intro || name == Frame || name == StandScale;

        public static string UsageOf(string name) => name switch
        {
            Stand => "<<stand left|center|right 인물Id [밝기0~100]>>",
            Intro => "<<intro 인물Id>>",
            Frame => "<<frame dialogue|narration>>",
            StandScale => "<<stand_scale left|center|right 배율% [초]>>",
            _ => "<<unstand left|center|right>>",
        };

        public static bool IsValid(string name, IReadOnlyList<string> args)
        {
            if (name == Unstand) return args.Count == 1 && TryParseSide(args[0], out _);
            if (name == Intro) return args.Count == 1;
            if (name == StandScale)
            {
                return args.Count is 2 or 3 && TryParseSide(args[0], out _) && int.TryParse(args[1], out var p) && p > 0
                    && (args.Count == 2 || (float.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s >= 0f));
            }
            if (name == Frame) return args.Count == 1 && TryParseFrame(args[0], out _);
            if (name != Stand || args.Count < 2 || args.Count > 3 || !TryParseSide(args[0], out _)) return false;
            return args.Count == 2 || (int.TryParse(args[2], out var b) && b >= 0 && b <= 100);
        }

        public static bool TryParseFrame(string text, out DialogueWindow frame)
        {
            switch (text)
            {
                case "dialogue": frame = DialogueWindow.Speech; return true;
                case "narration": frame = DialogueWindow.Narration; return true;
                default: frame = default; return false;
            }
        }

        public static bool TryParseSide(string text, out DialogueSide side)
        {
            switch (text)
            {
                case DialogueTags.Left: side = DialogueSide.Left; return true;
                case DialogueTags.Right: side = DialogueSide.Right; return true;
                case DialogueTags.Center: side = DialogueSide.Center; return true;
                default: side = default; return false;
            }
        }
    }

    /// <summary>
    /// 무대 연출 명령 라우터(설계 140 §5.2). Yarn 명령은 실행기에 한 번만 등록하고, 실행 시점의 무대(진행자가 Enter/Exit)로 보낸다 - 효과 명령 라우터와 같은 구조.
    /// 무대가 없거나 인자가 틀리면 경고만 하고 대본은 계속한다.
    /// </summary>
    public sealed class DialogueStageCommandRouter : IDialogueStageRouter, IDialogueIntroBinder
    {
        private readonly Action<string> warn;
        private IDialogueStageCommandTarget current;
        private ICharacterIntroPresenter intro;

        public DialogueStageCommandRouter(Action<string> warn) => this.warn = warn ?? (_ => { });

        public void Register(IDialogueCommandRegistry registry)
        {
            registry.AddCommand(DialogueStageCommands.Stand, (Action<string, string, int>)Stand);
            registry.AddCommand(DialogueStageCommands.Unstand, (Action<string>)Unstand);
            registry.AddCommand(DialogueStageCommands.Intro, (Func<string, IEnumerator>)Intro);
            registry.AddCommand(DialogueStageCommands.Frame, (Action<string>)Frame);
            registry.AddCommand(DialogueStageCommands.StandScale, (Action<string, int, float>)StandScale);
        }

        public void Enter(IDialogueStageCommandTarget target) => current = target;

        public void BindIntro(ICharacterIntroPresenter presenter) => intro = presenter;

        /// <summary>등장 연출(설계 140 §6) - 연출 화면이 닫힐 때까지 대본이 기다린다. 화면이 없으면(씬 미재빌드·언로드) 경고 후 바로 진행.</summary>
        public IEnumerator Intro(string personId)
        {
            if (intro == null || !intro.IsAvailable)
            {
                warn($"<<intro {personId}>>: 등장 연출 화면이 없다 - 건너뜀(Tools > Game > Build Field Scene)");
                yield break;
            }
            var done = false;
            intro.Play(personId, () => done = true);
            while (!done) yield return null;
        }

        public void Exit(IDialogueStageCommandTarget target)
        {
            if (current == target) current = null;
        }

        public void Stand(string side, string speakerId, int brightnessPercent = 100)
        {
            if (!TryTarget(DialogueStageCommands.Stand, side, out var target, out var parsed)) return;
            target.Stand(parsed, speakerId, Math.Clamp(brightnessPercent, 0, 100));
        }

        public void Unstand(string side)
        {
            if (!TryTarget(DialogueStageCommands.Unstand, side, out var target, out var parsed)) return;
            target.Unstand(parsed);
        }

        /// <summary>그림 크기 변경(설계 149 §4.3) - 대본은 기다리지 않는다. 다음 대사가 나오는 동안 시점이 다가가는 연출(148 35행)이라서다.</summary>
        public void StandScale(string side, int percent, float seconds = 0f)
        {
            if (!TryTarget(DialogueStageCommands.StandScale, side, out var target, out var parsed)) return;
            if (percent <= 0) warn($"<<stand_scale {side} {percent}>>: 배율은 양수다 - 건너뜀");
            else target.SetScale(parsed, percent / 100f, Math.Max(0f, seconds));
        }

        /// <summary>대사 출력 창 선택(기획 135 §4) - 해설만 있는 장면은 narration.</summary>
        public void Frame(string frame)
        {
            if (current == null) warn($"<<frame {frame}>>: 표시 중인 대화 무대가 없다 - 건너뜀");
            else if (DialogueStageCommands.TryParseFrame(frame, out var parsed)) current.SetFrame(parsed);
            else warn($"<<frame {frame}>>: dialogue/narration 중 하나다 - 건너뜀");
        }

        private bool TryTarget(string name, string sideText, out IDialogueStageCommandTarget target, out DialogueSide side)
        {
            target = current;
            side = default;
            if (target == null)
            {
                warn($"<<{name}>>: 표시 중인 대화 무대가 없다 - 건너뜀");
                return false;
            }
            if (!DialogueStageCommands.TryParseSide(sideText, out side))
            {
                warn($"<<{name} {sideText}>>: 자리는 left/center/right 중 하나다 - 건너뜀");
                return false;
            }
            return true;
        }
    }
}
