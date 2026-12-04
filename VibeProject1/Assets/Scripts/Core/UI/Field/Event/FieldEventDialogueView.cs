using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 이벤트 대화 화면(설계 89 §6.1) - 전체화면 반투명 배경 위 말풍선(일러1·2 사이)·좌우 스탠딩. 표시 전용 - 자리·밝기·이름은 StagedDialogueView가 정한다.
    /// 꼬리는 밝게 표시된(말하는) 자리를 가리키고, 서술·결과 줄(양쪽 어두움)은 숨긴다. 선택지는 선택 화면이 맡아 여기서는 그리지 않는다.
    /// 배경 전체가 클릭 받기라 화면 아무 곳이나 누르면 넘어간다. 루트 켜기·끄기는 패널(ViewRootPanel)이 한다 - 루트가 꺼지면 구독도 OnDisable에서 풀린다.
    /// </summary>
    public class FieldEventDialogueView : MonoBehaviour, IDialogueStageView
    {
        [SerializeField] private GameObject body;
        [SerializeField] private FieldDialogueClickCatcher clickCatcher;
        [SerializeField] private DialogueWindowView windows;
        [SerializeField] private GameObject leftTail;
        [SerializeField] private GameObject rightTail;
        [SerializeField] private GameObject leftRoot;
        [SerializeField] private Image leftFigure;
        [SerializeField] private TMP_Text leftName;
        [SerializeField] private GameObject rightRoot;
        [SerializeField] private Image rightFigure;
        [SerializeField] private TMP_Text rightName;
        // 중간 자리·인물 그림(설계 140 §5.1·§5.4) - 인스톨러 재실행 전이면 비어 있다(중간 자리는 그리지 않고 Placeholder 색).
        [SerializeField] private GameObject centerRoot;
        [SerializeField] private Image centerFigure;
        [SerializeField] private TMP_Text centerName;
        [SerializeField] private DialoguePortraitCatalog portraits;
        [SerializeField] private Button formationButton;

        private bool leftActive;
        private bool rightActive;

        public event Action Clicked;
        public event Action FormationRequested;

        private void OnEnable()
        {
            if (clickCatcher != null) clickCatcher.Clicked += RaiseClicked;
            if (formationButton != null) formationButton.onClick.AddListener(RaiseFormation);
        }

        private void OnDisable()
        {
            if (clickCatcher != null) clickCatcher.Clicked -= RaiseClicked;
            if (formationButton != null) formationButton.onClick.RemoveListener(RaiseFormation);
        }

        private void RaiseClicked() => Clicked?.Invoke();
        /// <summary>Hub(휴식 이벤트)는 정비창 열람 모드가 없어 버튼을 숨긴다(설계 109 §6.2) - 편집 화면이 열리면 이벤트 중 대열을 바꿀 수 있게 된다.</summary>
        public void SetFormationButtonVisible(bool visible)
        {
            if (formationButton != null) formationButton.gameObject.SetActive(visible);
        }

        private void RaiseFormation() => FormationRequested?.Invoke();

        public void SetVisible(bool visible) => body.SetActive(visible);

        public void SetWindow(DialogueWindow window, bool emphasis) => windows.SetWindow(window, emphasis);

        public void SetBubble(string speakerName, string text) => windows.SetBubble(speakerName, text);

        public void SetVisibleCharacters(int count) => windows.SetVisibleCharacters(count);

        public void SetContinueMarker(bool shown) => windows.SetContinueMarker(shown);

        public void SetStanding(DialogueSide side, StandingState state)
        {
            if (side == DialogueSide.Center && centerRoot == null) return;
            var root = side switch { DialogueSide.Left => leftRoot, DialogueSide.Center => centerRoot, _ => rightRoot };
            var figure = side switch { DialogueSide.Left => leftFigure, DialogueSide.Center => centerFigure, _ => rightFigure };
            var nameText = side switch { DialogueSide.Left => leftName, DialogueSide.Center => centerName, _ => rightName };
            var speaking = state.Visible && state.Highlighted;
            if (side == DialogueSide.Left) leftActive = speaking;
            else if (side == DialogueSide.Right) rightActive = speaking;   // 중간 자리는 말풍선 바로 위라 꼬리가 없다
            leftTail.SetActive(leftActive);
            rightTail.SetActive(rightActive);

            DialogueStageRenderer.SetStanding(root, figure, nameText, state, portraits);
        }
    }
}
