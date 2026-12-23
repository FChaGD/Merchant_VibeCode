using System;
using TMPro;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 대사 출력 패널 묶음(기획 135 §4) - 대사창(프레임)·해설용 대사창(검은 반투명)·강조창. 상행 대화 화면과 이벤트 대화 화면이 같은 부품을 쓴다.
    /// 강조창은 화면 전체를 덮는 반투명 필터 위에 뜬다 - 아래 창은 비운 채 남겨 위에 올라온 것을 보여 준다.
    /// </summary>
    public class DialogueWindowView : MonoBehaviour
    {
        [Serializable]
        public struct Panel
        {
            public GameObject Root;
            public TMP_Text Speaker; // 대사창만
            public TMP_Text Line;
            public GameObject ContinueMarker;
        }

        [SerializeField] private Panel speech;
        [SerializeField] private Panel narration;
        [SerializeField] private Panel emphasis;

        private Panel active;
        private Material lineMaterial;

        private Panel Active => active.Root != null ? active : speech;

        private void Awake()
        {
            lineMaterial = new Material(speech.Line.fontSharedMaterial);
            lineMaterial.SetFloat(ShaderUtilities.ID_WeightBold, DialogueEmphasis.BoldWeight);
            speech.Line.fontSharedMaterial = narration.Line.fontSharedMaterial = emphasis.Line.fontSharedMaterial = lineMaterial;
        }

        private void OnDestroy() => Destroy(lineMaterial);

        public void SetWindow(DialogueWindow window, bool isEmphasis)
        {
            var below = window == DialogueWindow.Narration ? narration : speech;
            speech.Root.SetActive(window == DialogueWindow.Speech);
            narration.Root.SetActive(window == DialogueWindow.Narration);
            emphasis.Root.SetActive(isEmphasis);
            active = isEmphasis ? emphasis : below;
            if (!isEmphasis) return;
            Write(below, string.Empty, string.Empty, false);
            below.ContinueMarker.SetActive(false);
        }

        public void SetBubble(string speakerName, string text) => Write(Active, speakerName, text, Active.Root == speech.Root);

        public void SetVisibleCharacters(int count) => Active.Line.maxVisibleCharacters = count;

        public void SetContinueMarker(bool shown) => Active.ContinueMarker.SetActive(shown);

        private static void Write(Panel panel, string speakerName, string text, bool onParchment)
        {
            if (panel.Speaker != null) panel.Speaker.text = speakerName;
            panel.Line.text = DialogueEmphasis.Apply(text, onParchment);
            panel.Line.maxVisibleCharacters = 0; // 새 줄은 타자 효과로 0부터
        }
    }
}
