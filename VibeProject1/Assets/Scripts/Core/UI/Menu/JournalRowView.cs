using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>정보·지식 목록의 항목 한 줄. 표시만 하고 클릭은 받은 델리게이트에 넘긴다.</summary>
    public class JournalRowView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Outline selectionOutline;
        [SerializeField] private GameObject newIcon;
        [SerializeField] private MenuButtonHighlightView highlight;

        public string EntryId { get; private set; }

        public void Bind(string entryId, string title, Action<string> onClicked)
        {
            EntryId = entryId;
            label.text = title;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClicked(entryId));
        }

        /// <summary>새 항목 표시. 이미 내용이 펼쳐진 줄은 아이콘만 두고 강조하지 않는다.</summary>
        public void SetNew(bool isNew, bool pulse)
        {
            newIcon.SetActive(isNew);
            if (isNew && pulse) highlight.Play();
            else highlight.Stop();
        }

        public void SetSelected(bool selected) => selectionOutline.enabled = selected;
    }
}
