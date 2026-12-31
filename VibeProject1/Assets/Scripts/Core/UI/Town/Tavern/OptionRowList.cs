using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>글자 버튼 줄 목록 - 비활성 원본을 복제해 재사용한다. 주점의 상대·키워드·제시 목록과 정탐 선택지가 함께 쓴다.</summary>
    [Serializable]
    public sealed class OptionRowList
    {
        [SerializeField] private RectTransform content;
        [SerializeField] private FieldEventOptionView template;

        private readonly List<FieldEventOptionView> rows = new();
        private int used;

        /// <param name="keepScroll">보고 있는 목록을 고쳐 그릴 때 - 아니면 맨 위부터 보인다.</param>
        public void Begin(bool keepScroll = false)
        {
            used = 0;
            if (!keepScroll) content.anchoredPosition = Vector2.zero;
        }

        public void Add(string text, bool available, Action onClick)
        {
            if (used == rows.Count) rows.Add(UnityEngine.Object.Instantiate(template, content));
            rows[used++].Show(text, available, onClick);
        }

        /// <summary>남은 줄을 숨긴다.</summary>
        public void End()
        {
            for (var i = used; i < rows.Count; i++) rows[i].Hide();
        }

        public void Clear()
        {
            Begin();
            End();
        }
    }
}
