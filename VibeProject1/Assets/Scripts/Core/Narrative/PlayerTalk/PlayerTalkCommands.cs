using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>플레이어 대화 명령 이름(설계 145 §5.1).</summary>
    public static class PlayerTalkCommandNames
    {
        public const string KeywordAdd = "keyword_add";
        public const string KeywordRemove = "keyword_remove";
        public const string ConfirmAdd = "talk_confirm_add";
        public const string ConfirmRemove = "talk_confirm_remove";
        public const string CompanionJoin = "companion_join";
        public const string CompanionLeave = "companion_leave";
    }

    /// <summary>
    /// 대본 검증용 Id 조회(설계 145 §2.3). TargetExists = 캐릭터 또는 외부 인물. ConfirmedSpeakerOf = 확정 대화 행의 대상(화자 1명), 없는 확정 대화면 null -
    /// 확정 대화는 그 대상의 스택에만 넣을 수 있다(다른 대상에 넣으면 고르기가 건너뛰어 원인을 찾기 어렵다).
    /// </summary>
    public sealed class PlayerTalkCommandRules
    {
        public Func<string, bool> KeywordExists = _ => false;
        public Func<string, bool> TargetExists = _ => false;
        public Func<string, string> ConfirmedSpeakerOf = _ => null;
        public Func<string, bool> PersonExists = _ => false;
    }

    /// <summary>
    /// 플레이어 대화 명령(설계 145 §5.1) - 키워드 부여·제거, 확정 대화 추가·제거, 동행 켜기·끄기. 효과 명령(EventEffectCommands)과 달리 이벤트 진행 여부와 무관하게
    /// 동작한다 - 대화 대본(키워드 연쇄)에서도 써야 해서다. 의존은 실행 때마다 읽는다(실행기에는 한 번만 등록하지만 대상은 나중에 해석될 수 있다).
    /// 실행 불가(없는 Id·인자 오류)는 경고 후 건너뛰고 대본은 계속한다.
    /// </summary>
    public sealed class PlayerTalkCommands
    {
        public const string ReplaceMode = "replace";
        public const string SortMode = "sort";

        private readonly Func<IPlayerTalkStateWriter> state;
        private readonly Func<IPartyMembership> party;
        private readonly Func<string, KeywordScope?> scopeOf;
        private readonly Func<string, string> personNameOf;
        private readonly Func<string, bool> targetExists;
        private readonly Func<string, string> confirmedSpeakerOf;
        private readonly Func<IAcquisitionNoticeSink> notices;
        private readonly Action<string> warn;

        /// <param name="targetExists">대화 대상 Id(캐릭터 또는 외부 인물)가 있는지.</param>
        /// <param name="confirmedSpeakerOf">확정 대화 행의 대상, 없는 확정 대화면 null(PlayerTalkCommandRules와 같은 규칙).</param>
        public PlayerTalkCommands(Func<IPlayerTalkStateWriter> state, Func<IPartyMembership> party, Func<string, KeywordScope?> scopeOf, Func<string, string> personNameOf,
            Func<string, bool> targetExists, Func<string, string> confirmedSpeakerOf, Func<IAcquisitionNoticeSink> notices, Action<string> warn)
        {
            this.state = state;
            this.party = party;
            this.scopeOf = scopeOf;
            this.personNameOf = personNameOf;
            this.targetExists = targetExists;
            this.confirmedSpeakerOf = confirmedSpeakerOf;
            this.notices = notices;
            this.warn = warn ?? (_ => { });
        }

        /// <summary>
        /// 실제 데이터로 Id 조회를 채워 만든다 - 상주 등록(PlayerTalkManager)과 디버그 창이 같은 규칙을 쓰게. 조회 대상도 실행 때마다 읽는다(위 요약과 같은 이유).
        /// 조회 대상이 없으면(Bootstrap 미재빌드) 그 Id는 없는 것으로 본다.
        /// </summary>
        public static PlayerTalkCommands Create(Func<IPlayerTalkStateWriter> state, Func<IPartyMembership> party, Func<IKeywordCatalogReader> keywords, Func<IEncounterContentReader> content,
            Func<ICharacterCatalogReader> characters, Func<IAcquisitionNoticeSink> notices, Action<string> warn)
        {
            return new PlayerTalkCommands(state, party,
                id => keywords() is { } k && k.TryGetKeyword(id, out var entry) ? entry.Scope : null,
                id => content() is { } c && c.TryGetPerson(id, out var person) ? person.Name : null,
                id => new SpeakerDirectory(characters(), content()).NameOf(id) != null,
                id => ConfirmedSpeakerOf(content(), id),
                notices, warn);
        }

        /// <summary>확정 대화 행의 대상(화자 1명, 설계 145 §2.1). 없는 확정 대화면 null.</summary>
        public static string ConfirmedSpeakerOf(IEncounterContentReader content, string dialogueId)
            => content != null && content.TryGetDialogue(dialogueId, out var entry) && entry.Occurrence == DialogueOccurrence.TalkConfirmed && entry.Speakers.Count > 0
                ? entry.Speakers[0]
                : null;

        public static bool IsKnown(string name) => UsageOf(name) != null;

        public static string UsageOf(string name) => name switch
        {
            PlayerTalkCommandNames.KeywordAdd => "<<keyword_add 키워드Id [대상Id]>>",
            PlayerTalkCommandNames.KeywordRemove => "<<keyword_remove 키워드Id [대상Id]>>",
            PlayerTalkCommandNames.ConfirmAdd => "<<talk_confirm_add 대상Id 확정대화Id 우선순위(1=최상) replace|sort>>",
            PlayerTalkCommandNames.ConfirmRemove => "<<talk_confirm_remove 대상Id 확정대화Id>>",
            PlayerTalkCommandNames.CompanionJoin => "<<companion_join 인물Id>>",
            PlayerTalkCommandNames.CompanionLeave => "<<companion_leave 인물Id>>",
            _ => null,
        };

        public static bool IsValid(string name, IReadOnlyList<string> args, PlayerTalkCommandRules rules)
        {
            switch (name)
            {
                case PlayerTalkCommandNames.KeywordAdd:
                case PlayerTalkCommandNames.KeywordRemove:
                    return (args.Count == 1 || args.Count == 2) && rules.KeywordExists(args[0]) && (args.Count == 1 || rules.TargetExists(args[1]));
                case PlayerTalkCommandNames.ConfirmAdd:
                    return args.Count == 4 && rules.TargetExists(args[0]) && rules.ConfirmedSpeakerOf(args[1]) == args[0]
                           && int.TryParse(args[2], out var p) && p > 0 && TryParseMode(args[3], out _);
                case PlayerTalkCommandNames.ConfirmRemove:
                    return args.Count == 2 && rules.TargetExists(args[0]) && rules.ConfirmedSpeakerOf(args[1]) == args[0];
                case PlayerTalkCommandNames.CompanionJoin:
                case PlayerTalkCommandNames.CompanionLeave:
                    return args.Count == 1 && rules.PersonExists(args[0]);
                default:
                    return false;
            }
        }

        public static bool TryParseMode(string text, out TalkConfirmMode mode)
        {
            mode = text == ReplaceMode ? TalkConfirmMode.Replace : TalkConfirmMode.Sort;
            return text == ReplaceMode || text == SortMode;
        }

        /// <summary>합류 안내 문구(기획 144 §12.2).</summary>
        public static string JoinNotice(string name) => $"'{name}' 합류";

        public void Register(IDialogueCommandRegistry registry)
        {
            registry.AddCommand(PlayerTalkCommandNames.KeywordAdd, (Action<string, string>)KeywordAdd);
            registry.AddCommand(PlayerTalkCommandNames.KeywordRemove, (Action<string, string>)KeywordRemove);
            registry.AddCommand(PlayerTalkCommandNames.ConfirmAdd, (Action<string, string, int, string>)ConfirmAdd);
            registry.AddCommand(PlayerTalkCommandNames.ConfirmRemove, (Action<string, string>)ConfirmRemove);
            registry.AddCommand(PlayerTalkCommandNames.CompanionJoin, (Action<string>)CompanionJoin);
            registry.AddCommand(PlayerTalkCommandNames.CompanionLeave, (Action<string>)CompanionLeave);
        }

        public void KeywordAdd(string keywordId, string targetId = null)
        {
            var writer = state();
            var scope = scopeOf(keywordId);
            if (writer == null || scope == null || !TargetOk(targetId))
            {
                warn($"<<{PlayerTalkCommandNames.KeywordAdd} {keywordId} {targetId}>>: 없는 키워드·대상 또는 상태 미연결 - 건너뜀");
                return;
            }
            if (!writer.AddKeyword(keywordId, scope.Value, targetId)) warn($"<<{PlayerTalkCommandNames.KeywordAdd} {keywordId}>>: 특수 키워드는 대상Id가 필요하다 - 건너뜀");
        }

        public void KeywordRemove(string keywordId, string targetId = null)
        {
            var writer = state();
            if (writer == null || scopeOf(keywordId) == null || !TargetOk(targetId))
            {
                warn($"<<{PlayerTalkCommandNames.KeywordRemove} {keywordId} {targetId}>>: 없는 키워드·대상 또는 상태 미연결 - 건너뜀");
                return;
            }
            writer.RemoveKeyword(keywordId, targetId);
        }

        public void ConfirmAdd(string targetId, string dialogueId, int priority, string mode)
        {
            var writer = state();
            if (writer == null || !ConfirmedOk(targetId, dialogueId) || priority <= 0 || !TryParseMode(mode, out var parsed))
            {
                warn($"<<{PlayerTalkCommandNames.ConfirmAdd} {targetId} {dialogueId} {priority} {mode}>>: 없는 대상·확정 대화(또는 다른 대상의 확정 대화)·인자 오류 - 건너뜀");
                return;
            }
            writer.AddConfirmed(targetId, dialogueId, priority, parsed);
        }

        public void ConfirmRemove(string targetId, string dialogueId)
        {
            var writer = state();
            if (writer == null || !ConfirmedOk(targetId, dialogueId))
            {
                warn($"<<{PlayerTalkCommandNames.ConfirmRemove} {targetId} {dialogueId}>>: 없는 대상·확정 대화(또는 다른 대상의 확정 대화) - 건너뜀");
                return;
            }
            writer.RemoveConfirmed(targetId, dialogueId);
        }

        public void CompanionJoin(string personId)
        {
            var membership = party();
            var name = personNameOf(personId);
            if (membership == null || name == null)
            {
                warn($"<<{PlayerTalkCommandNames.CompanionJoin} {personId}>>: 없는 인물 또는 상태 미연결 - 건너뜀");
                return;
            }
            var before = membership.StatusOf(personId);
            if (!membership.TryMakeCompanion(personId))
            {
                warn($"<<{PlayerTalkCommandNames.CompanionJoin} {personId}>>: 상단원을 상단에서 뺄 수 없어 동행자로 바꾸지 못함 - 건너뜀");
                return;
            }
            // 이미 일행인 인물의 전환은 합류가 아니다.
            if (before == PartyStatus.None) notices()?.Add(JoinNotice(name));
        }

        public void CompanionLeave(string personId)
        {
            var membership = party();
            if (membership == null || personNameOf(personId) == null)
            {
                warn($"<<{PlayerTalkCommandNames.CompanionLeave} {personId}>>: 없는 인물 또는 상태 미연결 - 건너뜀");
                return;
            }
            if (!membership.TryEndCompanion(personId)) warn($"<<{PlayerTalkCommandNames.CompanionLeave} {personId}>>: 동행자가 아님(상단원은 <<leave>>) - 건너뜀");
        }

        // 대상 생략(null)은 허용 - 공용 키워드 전체 부여·제거.
        private bool TargetOk(string targetId) => targetId == null || targetExists(targetId);

        private bool ConfirmedOk(string targetId, string dialogueId) => targetExists(targetId) && confirmedSpeakerOf(dialogueId) == targetId;
    }
}
