using UnityEngine;

namespace Game.Core
{
    /// <summary>주점 화면 바인딩(설계 177 §3) - 시설 화면 채널. 의존성: 정탐 창구(필수). 획득 안내 화면이 없으면 안내 없이 진행한다.</summary>
    internal sealed class TavernScreenBinding : HubScreenBinding<TavernPanel>
    {
        protected override TavernPanel Create(HubScreenContext context)
        {
            var talk = context.Optional<ITavernTalk>();
            if (talk?.Control == null)
            {
                Debug.LogWarning($"주점 화면에 필요한 {nameof(ITavernTalk)}가 연결되어 있지 않아 등록하지 못했다(Tools > Game > Build Bootstrap Scene).");
                return null;
            }

            var ui = context.SceneUIRoot;
            if (!ui.TryGetElement<TavernView>(TavernUIElementIds.Root, out var view)
                | !ui.TryGetElement<ProbeView>(TavernUIElementIds.Probe, out var probe)
                | !ui.TryGetElement<ProbeOfferView>(TavernUIElementIds.Offer, out var offer))
            {
                Debug.LogWarning("Hub UI에서 주점 화면 요소를 찾을 수 없어 등록하지 못했다(Tools > Game > Build Hub Scene).");
                return null;
            }

            talk.BindView(probe, ui.TryGetElement<AcquisitionNoticeView>(TavernUIElementIds.Notices, out var notices) ? new AcquisitionNoticeQueue(notices) : null);
            var panel = new TavernPanel(view, probe, offer, talk, context.UIManager);
            context.Panels.RegisterScreenPanel(panel);
            return panel;
        }
    }
}
