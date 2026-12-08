using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// "대화" 버튼 + 대상 목록 → 주제 목록(설계 88 §6, 145 §6.2). 표시 전용 - 모달이 아니어서 열려 있어도 상행은 계속된다. 버튼 활성 = 상단 버튼 조건(화면 공개·인카운터,
    /// FieldUIController) × 대화 조건(대화 중·상행 정지 아님, 진행자). 버튼이 꺼지면 목록도 닫는다. 두 목록은 같은 자리·같은 줄 풀을 쓴다 - 한 번에 하나만 보여서다.
    /// 줄은 템플릿에서 처음 필요할 때만 만들고 재사용한다.
    /// </summary>
    public class FieldManualTalkView : MonoBehaviour, IManualTalkView
    {
        private const float HeardAlpha = 0.5f;
        private const string BackLabel = "뒤로";

        [SerializeField] private Button talkButton;
        [SerializeField] private GameObject memberList;
        [SerializeField] private Button memberTemplate;
        [SerializeField] private TMP_Text topicHeader;

        private sealed class MemberRow
        {
            public Button Button;
            public TMP_Text Label;
            public CanvasGroup Group;
        }

        private readonly List<MemberRow> rows = new();
        private bool topLevelAllowed = true;
        private bool talkAllowed;

        public event Action OpenRequested;
        public event Action<string> MemberChosen;
        public event Action<string> TopicChosen;
        public event Action BackRequested;
        public event Action ListClosed;

        private void Awake()
        {
            talkButton.onClick.AddListener(HandleTalkClicked);
            memberList.SetActive(false);
            Apply();
        }

        public void SetTopLevelAllowed(bool allowed)
        {
            topLevelAllowed = allowed;
            Apply();
        }

        public void SetTalkAllowed(bool allowed)
        {
            talkAllowed = allowed;
            Apply();
        }

        public void ShowMembers(IReadOnlyList<TalkTarget> members)
        {
            SetHeader(null);
            for (var i = 0; i < members.Count; i++)
            {
                var id = members[i].Id;
                SetRow(i, members[i].Name, 1f, () => MemberChosen?.Invoke(id));
            }
            HideRowsFrom(members.Count);
            memberList.SetActive(true);
        }

        // 맨 위 대상 이름, 맨 아래 "뒤로"(설계 145 §6.1). 청취한 키워드는 흐리지만 반복 대사를 들을 수 있어 누를 수 있다.
        public void ShowTopics(string targetName, IReadOnlyList<TalkTopic> topics)
        {
            SetHeader(targetName);
            for (var i = 0; i < topics.Count; i++)
            {
                var keywordId = topics[i].KeywordId;
                SetRow(i, topics[i].Name, topics[i].Heard ? HeardAlpha : 1f, () => TopicChosen?.Invoke(keywordId));
            }
            SetRow(topics.Count, BackLabel, 1f, () => BackRequested?.Invoke());
            HideRowsFrom(topics.Count + 1);
            memberList.SetActive(true);
        }

        public void HideMembers() => memberList.SetActive(false);

        private void HandleTalkClicked()
        {
            if (memberList.activeSelf) CloseSelf();
            else OpenRequested?.Invoke();
        }

        private void Apply()
        {
            var on = topLevelAllowed && talkAllowed;
            talkButton.interactable = on;
            if (!on && memberList.activeSelf) CloseSelf();
        }

        // 진행자가 모르는 닫기 - 알리지 않으면 진행자는 열린 줄 알고 상태 변경 때 목록을 다시 띄운다.
        private void CloseSelf()
        {
            HideMembers();
            ListClosed?.Invoke();
        }

        private void SetHeader(string text)
        {
            if (topicHeader == null) return;
            topicHeader.gameObject.SetActive(text != null);
            if (text != null) topicHeader.text = text;
        }

        private void SetRow(int index, string label, float alpha, UnityEngine.Events.UnityAction onClick)
        {
            var row = GetRow(index);
            row.Button.gameObject.SetActive(true);
            row.Button.interactable = true;
            row.Group.alpha = alpha;
            row.Label.text = label;
            row.Button.onClick.RemoveAllListeners();
            row.Button.onClick.AddListener(onClick);
        }

        private void HideRowsFrom(int index)
        {
            for (var i = index; i < rows.Count; i++) rows[i].Button.gameObject.SetActive(false);
        }

        private MemberRow GetRow(int index)
        {
            while (rows.Count <= index)
            {
                var button = Instantiate(memberTemplate, memberTemplate.transform.parent);
                rows.Add(new MemberRow
                {
                    Button = button,
                    Label = button.GetComponentInChildren<TMP_Text>(true),
                    Group = button.GetComponent<CanvasGroup>(),
                });
            }
            return rows[index];
        }
    }
}
