using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>확정 대화 추가 방식(기획 144 §7.1). Yarn 인자 이름은 replace / sort.</summary>
    public enum TalkConfirmMode { Replace, Sort }

    /// <summary>대상이 볼 수 있는 키워드 한 개. Order = 부여 시 전역 번호(주제 목록 획득순).</summary>
    public readonly struct HeldKeyword
    {
        public string KeywordId { get; }
        public int Order { get; }
        public HeldKeyword(string keywordId, int order) { KeywordId = keywordId; Order = order; }
    }

    /// <summary>플레이어 대화 상태 조회(설계 145 §3.1) - 고르기 규칙·진행자·디버그가 받는다. 쓰기는 명령·디버그만 갖도록 나눴다(ISP).</summary>
    public interface IPlayerTalkStateReader
    {
        /// <summary>대상이 볼 수 있는 키워드(공용 + 그 대상의 특수), Order 오름차순.</summary>
        IReadOnlyList<HeldKeyword> KeywordsOf(string targetId);
        bool TryGetTopConfirmed(string targetId, out string dialogueId);
        /// <summary>대상의 확정 대화 스택(맨 위부터) - 디버그 표시용.</summary>
        IReadOnlyList<string> ConfirmedOf(string targetId);
        /// <summary>동행 인물(합류순).</summary>
        IReadOnlyList<string> Companions { get; }
        bool IsCompanion(string personId);
    }

    public interface IPlayerTalkStateWriter
    {
        /// <summary>공용이면 targetId는 그 대상의 제외만 푼다(null 허용). 특수는 targetId 필수 - 없으면 false.</summary>
        bool AddKeyword(string keywordId, KeywordScope scope, string targetId);
        /// <summary>targetId null = 전원에게서 제거.</summary>
        void RemoveKeyword(string keywordId, string targetId);
        void AddConfirmed(string targetId, string dialogueId, int priority, TalkConfirmMode mode);
        void RemoveConfirmed(string targetId, string dialogueId);
        void SetCompanion(string personId, bool on);
        void Clear();
    }

    public interface IPlayerTalkStateChangeSignal
    {
        event Action Changed;
    }
}
