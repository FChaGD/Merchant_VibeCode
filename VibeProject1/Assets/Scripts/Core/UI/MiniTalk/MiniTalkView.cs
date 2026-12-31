using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    public static class MiniTalkUIElementIds
    {
        public const string Window = "MiniTalk.Window";
    }

    /// <summary>
    /// 미니 대사창 표시(설계 176 §6) - 왼쪽 원형 얼굴, 오른쪽 이름·대사. 루트는 켜 두고 Body만 켜고 끈다(배선이 루트를 찾는다).
    /// 스탠딩 일러스트가 없는 인물은 기존 대화 화면과 같은 임시 색으로 원을 채운다.
    /// </summary>
    public class MiniTalkView : MonoBehaviour, IMiniTalkView
    {
        [SerializeField] private GameObject body;
        [SerializeField] private Image face;
        [SerializeField] private TMP_Text speaker;
        [SerializeField] private TMP_Text line;
        [SerializeField] private DialoguePortraitCatalog portraits;

        public bool IsAvailable => this != null;

        public void Show(string speakerName, string text, string portraitKey, Color faceColor)
        {
            Sprite sprite = null;
            var hasPortrait = portraits != null && portraits.TryGet(portraitKey, out sprite);
            face.sprite = sprite;
            face.preserveAspect = hasPortrait;
            face.color = hasPortrait ? Color.white : faceColor;
            speaker.text = speakerName;
            line.text = DialogueEmphasis.Apply(text, onParchment: false);
            line.maxVisibleCharacters = 0;
            body.SetActive(true);
        }

        public void SetVisibleLength(int length) => line.maxVisibleCharacters = length;

        public void Hide() => body.SetActive(false);
    }
}
