using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 주점 화면(기획 175, 설계 177 §6) - 상대와 주제를 고르면 정탐으로 바뀌고, 중단하면 돌아온다. 정탐 화면은 같은 시설 화면 안의 상태라 따로 여는 패널이 아니다.
    /// 정탐 중에는 시설을 나갈 수 없다 - 마무리 대사를 거치는 중단이 유일한 길이다.
    /// </summary>
    public sealed class TavernPanel : IUIPanel, IPanelCloseGuard, IDisposable
    {
        private readonly TavernView view;
        private readonly ProbeView probeView;
        private readonly ProbeOfferView offerView;
        private readonly ITavernTalk talk;
        private readonly IProbeControl control;
        private List<TavernContact> contacts = new();
        private string selectedId;

        public string PanelId => UIPanelIds.Facility(TownFacilityIds.Tavern);

        public TavernPanel(TavernView view, ProbeView probeView, ProbeOfferView offerView, ITavernTalk talk, IUIManager uiManager)
        {
            this.view = view;
            this.probeView = probeView;
            this.offerView = offerView;
            this.talk = talk;
            control = talk.Control;

            view.Bind(() => uiManager.Close(PanelId), ChooseTopic);
            probeView.Bind(ChooseAction, control.Back, control.Interrupt);
            control.Changed += HandleChanged;
            control.Finished += HandleFinished;
            view.gameObject.SetActive(false);
        }

        public void Open()
        {
            view.gameObject.SetActive(true);
            ShowMenu();
        }

        // Close()는 표시/숨김만 한다. 나가기 버튼은 이 메서드를 직접 부르지 않고 UIManager.Close(PanelId)에 위임한다.
        public void Close() => view.gameObject.SetActive(false);

        public bool TryPrepareClose() => !control.IsRunning;

        public void Dispose()
        {
            control.Changed -= HandleChanged;
            control.Finished -= HandleFinished;
        }

        // 정탐에서 돌아올 때도 다시 읽는다 - 정탐 결과로 상대나 키워드가 바뀔 수 있다.
        private void ShowMenu()
        {
            offerView.Hide();
            probeView.SetShown(false);
            view.HideKeywords();
            view.SetMenuVisible(true);
            contacts = talk.Contacts();
            Select(Math.Max(0, contacts.FindIndex(c => c.PersonId == selectedId)));
        }

        private void Select(int index)
        {
            var any = index < contacts.Count;
            selectedId = any ? contacts[index].PersonId : null;
            view.HideKeywords();
            view.ShowContacts(contacts, any ? index : -1, Select);
            foreach (ProbeTopic topic in Enum.GetValues(typeof(ProbeTopic))) view.SetTopicAvailable(topic, any && talk.HasTopic(selectedId, topic));
        }

        private void ChooseTopic(ProbeTopic topic)
        {
            if (topic == ProbeTopic.Keyword) view.ShowKeywords(talk.KeywordsOf(selectedId), id => Begin(ProbeTopic.Keyword, id));
            else Begin(topic, null);
        }

        // 화면을 먼저 바꾼다 - 시작하면서 버튼 상태 알림이 바로 온다.
        private void Begin(ProbeTopic topic, string keyword)
        {
            view.SetMenuVisible(false);
            probeView.SetShown(true);
            if (!talk.TryBegin(selectedId, topic, keyword)) ShowMenu();
        }

        private void ChooseAction(ProbeAction action)
        {
            if (!control.CanUse(action)) return;
            talk.SetChoosing(true);
            var isMoney = action == ProbeAction.Money;
            offerView.Show(TitleOf(action), isMoney, talk.Offers.MaxMoney, talk.Offers.ListItems(valuableOnly: isMoney), offer =>
            {
                EndChoosing();
                control.Use(action, offer);
            }, EndChoosing);
        }

        private void EndChoosing()
        {
            offerView.Hide();
            talk.SetChoosing(false);
        }

        private void HandleChanged()
        {
            if (probeView.IsAvailable && control.IsRunning) probeView.SetButtons(control);
        }

        private void HandleFinished()
        {
            if (view != null) ShowMenu();   // 씬이 내려가며 버린 정탐이면 화면이 없다
        }

        public static string TitleOf(ProbeAction action) => action switch
        {
            ProbeAction.Money => "금전 제시",
            ProbeAction.Pressure => "압박하기",
            ProbeAction.Persuade => "설득",
            ProbeAction.Refute => "논파",
            _ => "속임수",
        };

        public static string TitleOf(ProbeTopic topic) => topic switch
        {
            ProbeTopic.Geography => "지리",
            ProbeTopic.Talent => "인재",
            ProbeTopic.Rumor => "소문",
            _ => "일반 키워드",
        };
    }
}
