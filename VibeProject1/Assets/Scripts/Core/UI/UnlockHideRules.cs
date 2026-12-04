using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 해금 키 → 화면 요소 대응표와 숨김 규칙 조립(설계 137 §6.5). 인스톨러(CanvasGroup 부착)와 씬 배선(규칙 등록)이 같은 표를 읽는다 -
    /// 한쪽에만 요소를 더하면 CanvasGroup이 없어 숨지 않거나, 붙였는데 규칙이 없는 어긋남이 생기기 때문이다.
    /// 재화 칸은 아이콘·숫자에 각각 CanvasGroup을 단다 - 칸 묶음을 새로 만들면 가로 레이아웃이 바뀌고, CanvasGroup 숨김은 자리를 유지해 "빈칸 유지"가 그대로 성립한다.
    /// </summary>
    public static class UnlockHideRules
    {
        /// <summary>규칙 한 줄. Keys가 여러 개면 패널 규칙(전부 잠겼을 때만 숨김).</summary>
        public readonly struct Target
        {
            public IReadOnlyList<string> Keys { get; }
            public IReadOnlyList<string> ElementIds { get; }

            public Target(IReadOnlyList<string> keys, params string[] elementIds)
            {
                Keys = keys;
                ElementIds = elementIds;
            }
        }

        private static Target One(string key, params string[] ids) => new(new[] { key }, ids);

        public static readonly IReadOnlyList<Target> Hub = new[]
        {
            One(UnlockKeys.Departure, HubUIElementIds.DepartureButton),
            One(UnlockKeys.Formation, HubUIElementIds.FormationButton),
            One(UnlockKeys.Tactics, HubUIElementIds.TacticsButton),
            One(UnlockKeys.CurrencyGold, HubUIElementIds.CurrencyGoldSection),
            One(UnlockKeys.CurrencyWagonCount, HubUIElementIds.CurrencyWagonIcon, HubUIElementIds.CurrencyWagonCount),
            One(UnlockKeys.CurrencyUnitCount, HubUIElementIds.CurrencyUnitIcon, HubUIElementIds.CurrencyUnitCount),
            One(UnlockKeys.CurrencyReputation, HubUIElementIds.CurrencyReputationIcon, HubUIElementIds.CurrencyReputation),
            new(UnlockKeys.KeysOfPanel(UnlockKeys.PanelCurrency), HubUIElementIds.CurrencyPanelRoot),
            One(UnlockKeys.Date, HubUIElementIds.DatePanelRoot),
            One(UnlockKeys.InventoryTradeGoods, HubUIElementIds.InventoryShortcutButton(InventoryPopupIds.TradeGoods)),
            One(UnlockKeys.InventoryEquipment, HubUIElementIds.InventoryShortcutButton(InventoryPopupIds.Equipment)),
            One(UnlockKeys.InventoryConsumable, HubUIElementIds.InventoryShortcutButton(InventoryPopupIds.Consumable)),
            One(UnlockKeys.InventoryPersonalItem, HubUIElementIds.InventoryShortcutButton(InventoryPopupIds.PersonalItem)),
            new(UnlockKeys.KeysOfPanel(UnlockKeys.PanelInventoryShortcuts), HubUIElementIds.InventoryShortcutRoot),
        };

        public static readonly IReadOnlyList<Target> Field = new[]
        {
            One(UnlockKeys.Formation, FieldUIElementIds.FormationButton, FieldEventUIElementIds.DialogueFormationButton, FieldEventUIElementIds.ChoiceFormationButton),
            One(UnlockKeys.Tactics, FieldUIElementIds.TacticsButton),
            One(UnlockKeys.ManualTalk, FieldDialogueUIElementIds.ManualTalk),
            One(UnlockKeys.MovementGauge, FieldUIElementIds.ProgressGauge),
        };

        /// <summary>해금 판정이 없으면(테스트·옛 씬) 아무것도 넣지 않는다 - 현재 동작(전부 보임)과 같다.</summary>
        /// <param name="alsoRequired">키 하나짜리 규칙에 더할 조건(AND) - 출발 버튼은 대기 중인 시나리오 이동이 있으면 잠겨 있어도 보인다(설계 138 §4.4).</param>
        public static void Add(IReadOnlyList<Target> targets, SceneUIRoot root, IUnlockReader unlocks, List<LayerHideRule> rules,
            IReadOnlyDictionary<string, IUIHideCondition> alsoRequired = null)
        {
            if (unlocks == null || root == null) return;
            foreach (var target in targets)
            {
                var layers = new List<CanvasGroup>();
                foreach (var id in target.ElementIds)
                {
                    if (root.TryGetElement<CanvasGroup>(id, out var group)) layers.Add(group);
                    else Debug.LogWarning($"해금 숨김: '{id}' 요소(CanvasGroup)를 찾을 수 없다(씬 인스톨러 재실행 필요).");
                }
                if (layers.Count == 0) continue;
                var condition = target.Keys.Count == 1 ? UIHideConditions.Locked(unlocks, target.Keys[0]) : UIHideConditions.AllLocked(unlocks, target.Keys);
                if (target.Keys.Count == 1 && alsoRequired != null && alsoRequired.TryGetValue(target.Keys[0], out var extra)) condition = UIHideConditions.All(condition, extra);
                rules.Add(new LayerHideRule(condition, layers));
            }
        }

        public static IEnumerable<string> ElementIds(IReadOnlyList<Target> targets)
        {
            foreach (var target in targets)
            {
                foreach (var id in target.ElementIds) yield return id;
            }
        }
    }
}
