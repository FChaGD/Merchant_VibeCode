using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>메뉴의 정보(유동적인 정보·단서)와 지식(고정된 세계관·시스템) 탭(기획 158 §3.1).</summary>
    public enum JournalTab { Info, Knowledge }

    public enum JournalLineKind { Title, Flavor, Body }

    [Serializable]
    public sealed class JournalCategoryRow
    {
        public string Id;
        public JournalTab Tab;
        public int Order;
        public string Name;
    }

    [Serializable]
    public sealed class JournalEntryRow
    {
        public string Id;
        public string Category;
        public int Order;
    }

    [Serializable]
    public sealed class JournalLineRow
    {
        public string Id;
        public string Entry;
        public JournalLineKind Kind;
        public int Order;
        /// <summary>대화 조건과 같은 형식(`seen:A; !flag:b`). 빈칸 = 항목이 보이면 항상 표시.</summary>
        public string Condition;
        public string Text;
    }

    /// <summary>Journal.xlsx 내용(설계 159 §4.1). 자산 밖에 둬 규칙을 Unity 없이 검증한다.</summary>
    [Serializable]
    public sealed class JournalTable
    {
        public List<JournalCategoryRow> Categories = new();
        public List<JournalEntryRow> Entries = new();
        public List<JournalLineRow> Lines = new();
    }

    /// <summary>지금 보이는 항목 하나. Flavor가 없으면 null.</summary>
    public sealed class JournalEntry
    {
        public string Id { get; }
        public string Title { get; }
        public string Flavor { get; }
        public IReadOnlyList<string> Body { get; }
        /// <summary>설명 앞에 붙는 안내(키워드의 "물어볼 상대"). 얻은 내용이 아니라서 Body와 나눈다. 없으면 null.</summary>
        public string Hint { get; }

        public JournalEntry(string id, string title, string flavor, IReadOnlyList<string> body, string hint = null)
        {
            Id = id;
            Title = title;
            Flavor = flavor;
            Body = body;
            Hint = hint;
        }
    }

    public sealed class JournalSection
    {
        public string Name { get; }
        public IReadOnlyList<JournalEntry> Entries { get; }
        public JournalSection(string name, IReadOnlyList<JournalEntry> entries) { Name = name; Entries = entries; }
    }

    /// <summary>탭 내용 조회. 메뉴가 열린 동안 게임이 멈춰 내용이 바뀌지 않으므로 탭을 보여줄 때마다 읽는다 - 갱신 신호는 메뉴 버튼 강조용이다.</summary>
    public interface IJournalReader
    {
        IReadOnlyList<JournalSection> Read(JournalTab tab);
        /// <summary>탭에 새 내용이 생기거나 내용이 바뀌면 발생한다.</summary>
        event Action<JournalTab> Updated;
    }

    /// <summary>새로 생기거나 바뀐 뒤 아직 보지 않은 항목. 항목 Id는 두 탭을 통틀어 겹치지 않는다(JournalTableValidator).</summary>
    public interface IJournalSeenState
    {
        bool HasUnseen(JournalTab tab);
        bool IsUnseen(string entryId);
        void MarkSeen(string entryId);
    }
}
