using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// '이동' 창(설계 138 §4.2). 대기 중인 시나리오 이동 하나를 보여 준다 - 지점 2·도로 1, 정보 패널 2개(테이블이 덮어쓴 이름·설명·아이콘), 도착지를 누르면 나타나는 출발 버튼.
    /// 닫기 버튼이 없다 - 대기 이동은 반드시 출발로 끝난다(§1). 패널 로직은 Bootstrap(UIManager 하위), 시각 요소는 Hub 씬(UI 패널 패턴).
    /// 아이콘 그림('현 위치'·'?')이 생성되기 전까지는 인스톨러가 기존 도시 표식을 연결한다(§4.2).
    /// </summary>
    public class ScenarioMovePanel : MonoBehaviour, IUIPanel
    {
        [SerializeField] private TripMapMarkerView cityMarkerPrefab;
        [SerializeField] private TripRoadLineView roadLinePrefab;
        [SerializeField] private Sprite currentLocationIcon;
        [SerializeField] private Sprite unknownIcon;

        public string PanelId => UIPanelIds.ScenarioMove;

        private readonly ScenarioMoveSelection selection = new();
        private GameObject panelRoot;
        private TripLocationInfoView originInfo;
        private TripLocationInfoView destinationInfo;
        private Button startButton;
        private ScenarioMoveMapPresenter mapPresenter;
        private IScenarioMovePending pending;
        private IScenarioMoveTableReader table;
        private IWorldMapReader map;
        private ScenarioMoveDeparture departure;
        private ScenarioMoveRow current;

        private void Awake() => selection.Changed += HandleSelectionChanged;

        public void RegisterScenarioMoveUI(SceneUIRoot sceneUIRoot, IScenarioMovePending pending, IScenarioMoveTableReader table, IWorldMapReader map, ScenarioMoveDeparture departure)
        {
            this.pending = pending;
            this.table = table;
            this.map = map;
            this.departure = departure;
            mapPresenter = null;
            panelRoot = null;
            current = null;

            if (!TryBind(sceneUIRoot, out var area, out var content)) return;
            if (map != null && cityMarkerPrefab != null && roadLinePrefab != null)
                mapPresenter = new ScenarioMoveMapPresenter(area, content, cityMarkerPrefab, roadLinePrefab, map);
            else Debug.LogWarning($"{nameof(ScenarioMovePanel)}: 월드 지도나 표식·도로 프리팹이 없어 지도를 그리지 않는다(Tools > Game > Build Bootstrap Scene).");

            startButton.onClick.RemoveAllListeners();
            startButton.onClick.AddListener(HandleStart);
            panelRoot.SetActive(false);
        }

        public void Open()
        {
            if (panelRoot == null) return;
            current = null;
            if (pending?.PendingId is not { } id || table == null || !table.TryGet(id, out current))
            {
                Debug.LogWarning($"{nameof(ScenarioMovePanel)}: 대기 중인 시나리오 이동이 없거나 테이블에 없어 빈 창을 연다.");
            }

            selection.Reset();
            startButton.gameObject.SetActive(false);
            panelRoot.SetActive(true);
            if (current == null)
            {
                originInfo.Clear();
                destinationInfo.Clear();
                return;
            }

            var originIcon = IconOf(current.FromIcon);
            var destinationIcon = IconOf(current.ToIcon);
            originInfo.Show(Info(current.FromCityId, current.FromName, current.FromDescription, originIcon));
            destinationInfo.Show(Info(current.ToCityId, current.ToName, current.ToDescription, destinationIcon));
            // 패널을 켠 뒤 그린다 - 지도 영역 크기(축소 비율)는 레이아웃이 잡힌 뒤에 정확하다.
            Canvas.ForceUpdateCanvases();
            mapPresenter?.Show(current, originIcon, destinationIcon, selection.Click);
        }

        // 순수 "숨기기"만 한다. 화면 전환은 UIManager.Close(PanelId)가 결정하므로 외부에서 이 메서드를 직접 호출하지 말 것.
        public void Close()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void HandleSelectionChanged()
        {
            if (startButton == null || !selection.DestinationSelected) return;
            startButton.gameObject.SetActive(true);
            mapPresenter?.MarkDestinationSelected();
        }

        private void HandleStart()
        {
            if (current == null || departure == null) return;
            startButton.interactable = false; // 전환 커튼 동안 두 번 눌리지 않게 - 새 Hub 로드는 버튼을 다시 만든다
            departure.Depart(current);
        }

        private Sprite IconOf(string key) => key switch
        {
            ScenarioMoveIconKeys.CurrentLocation => currentLocationIcon,
            ScenarioMoveIconKeys.Unknown => unknownIcon,
            _ => null,
        };

        // 빈칸이면 도시 실제 값(§3). 아이콘이 없으면 표식 프리팹 그림.
        private ITripLocationInfo Info(int cityId, string name, string description, Sprite icon)
        {
            WorldCity city = null;
            var hasCity = map != null && map.TryGetCity(cityId, out city);
            var displayName = !string.IsNullOrEmpty(name) ? name : map != null ? TripCityNames.DisplayName(map, cityId) : TripCityNames.Fallback(cityId);
            var text = !string.IsNullOrEmpty(description) ? description : hasCity && !string.IsNullOrEmpty(city.Description) ? city.Description : PlaceholderText.Missing;
            return new PlaceholderTripLocationInfo(cityId, displayName, text, icon != null ? icon : cityMarkerPrefab != null ? cityMarkerPrefab.Icon : null);
        }

        private bool TryBind(SceneUIRoot root, out RectTransform area, out RectTransform content)
        {
            area = null;
            content = null;
            if (!root.TryGetElement<RectTransform>(ScenarioMoveUIElementIds.PanelRoot, out var panel)) return Missing(ScenarioMoveUIElementIds.PanelRoot);
            if (!root.TryGetElement(ScenarioMoveUIElementIds.MapArea, out area)) return Missing(ScenarioMoveUIElementIds.MapArea);
            if (!root.TryGetElement(ScenarioMoveUIElementIds.MapContent, out content)) return Missing(ScenarioMoveUIElementIds.MapContent);
            if (!root.TryGetElement(ScenarioMoveUIElementIds.OriginInfoRoot, out originInfo)) return Missing(ScenarioMoveUIElementIds.OriginInfoRoot);
            if (!root.TryGetElement(ScenarioMoveUIElementIds.DestinationInfoRoot, out destinationInfo)) return Missing(ScenarioMoveUIElementIds.DestinationInfoRoot);
            if (!root.TryGetElement(ScenarioMoveUIElementIds.StartButton, out startButton)) return Missing(ScenarioMoveUIElementIds.StartButton);
            panelRoot = panel.gameObject;
            return true;
        }

        private static bool Missing(string id)
        {
            Debug.LogWarning($"{nameof(ScenarioMovePanel)}: '{id}' 요소를 찾을 수 없다(Tools > Game > Build Hub Scene).");
            return false;
        }

        private void OnDestroy() => selection.Changed -= HandleSelectionChanged;
    }
}
