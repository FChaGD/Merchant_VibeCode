using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>스탠딩 자리. Center는 설계 140 §5.1에서 추가 - 값 순서를 바꾸지 말 것(직렬화되지 않지만 기존 비교 코드가 Left/Right를 쓴다).</summary>
    public enum DialogueSide { Left, Right, Center }

    /// <summary>대사 출력 창(기획 135 §4) - 대사창(프레임, 인물 대화가 있는 장면) / 해설용 대사창(검은 반투명, 해설만 있는 장면).</summary>
    public enum DialogueWindow { Speech, Narration }

    /// <summary>
    /// 스탠딩 한 자리의 표시 상태. Visible=false면 그 자리를 숨긴다(대화에 나오지 않는 자리, 설계 88 §5.2).
    /// Brightness = 원래 색이 보이는 정도 0~1(설계 140 §5.2, 강조/어둡게 계수와 곱한다). PortraitKey = 인물 그림 키(빈칸이면 Placeholder 색 사각형).
    /// </summary>
    public readonly struct StandingState
    {
        public bool Visible { get; }
        public string Name { get; }
        public Color Color { get; }
        public bool Highlighted { get; }
        public float Brightness { get; }
        public string PortraitKey { get; }
        /// <summary>그림 자산 키 대신 직접 넘긴 그림(설계 141 §7 아이템·마차 아이콘). 있으면 키보다 먼저 쓴다.</summary>
        public Sprite Sprite { get; }

        public StandingState(bool visible, string name, Color color, bool highlighted, float brightness = 1f, string portraitKey = null, Sprite sprite = null)
        {
            Sprite = sprite;
            Visible = visible;
            Name = name ?? string.Empty;
            Color = color;
            Highlighted = highlighted;
            Brightness = brightness;
            PortraitKey = portraitKey ?? string.Empty;
        }

        public static StandingState Hidden => new(false, string.Empty, Color.clear, false);
    }

    /// <summary>
    /// 말풍선·좌우 스탠딩 화면 계약(설계 88 §5, 89 이벤트 대화 화면도 같은 계약). 자리·이름·색·밝기 결정은 StagedDialogueView가 하고,
    /// 구현은 받은 값을 그리기만 한다 - 자리 규칙을 Unity 없이 검증하기 위해서다. 선택지는 IDialogueOptionsView로 나눴다 - 이벤트 대화 화면은
    /// 선택지를 별도 선택 화면이 맡아 빈 구현으로 채우고 있었다(Docs/Refactor/2026-10-26_씬전용.md SS-12).
    /// </summary>
    public interface IDialogueStageView
    {
        void SetVisible(bool visible);
        /// <summary>이번 줄을 낼 창. over면 그 창을 비운 채 두고 필터를 깐 위에 겹쳐 띄운다. SetBubble보다 먼저 온다.</summary>
        void SetWindow(DialogueWindow window, bool emphasis);
        /// <summary>새 줄. 보이는 글자 수는 0부터 다시 시작한다.</summary>
        void SetBubble(string speakerName, string text);
        void SetVisibleCharacters(int count);
        void SetContinueMarker(bool shown);
        void SetStanding(DialogueSide side, StandingState state);
    }

    /// <summary>자리 그림 크기 연출(설계 149 §4.3) - 이벤트 대화 화면만 구현한다. 이름표는 그대로 두고 그림만 바꾼다.</summary>
    public interface IDialogueStandingScaleView
    {
        void SetStandingScale(DialogueSide side, float scale, float seconds);
    }

    /// <summary>말풍선 아래 선택지(설계 88 §5) - 상행 대화 화면만 구현한다. 이벤트 선택지는 선택 화면(EventPresentationTarget)이 맡는다.</summary>
    public interface IDialogueOptionsView
    {
        void ShowOptions(IReadOnlyList<DialogueOptionData> options, Action<int> onChosen);
        void SetOptionTimeRemaining(float fraction01);
        void HideOptions();
    }

    /// <summary>
    /// 화자 자리(설계 88 §5.3) - 화자마다 첫 대사의 `#left`/`#right`/`#center`로 자리가 정해지고 대화 끝까지 유지된다. 태그가 없거나 같은 자리를 두 화자가 쓰는 대본은
    /// 콘텐츠 검증이 막지만, 실행 중엔 멈추지 않도록 빈 자리(왼쪽 먼저)에 두거나 최근 화자로 덮어쓴다.
    /// 명시 배치(`stand`, 설계 140 §5.2)는 자동 배정보다 우선한다 - 이미 선 인물은 말해도 새 자리를 받지 않는다. 같은 인물은 한 자리에만 선다.
    /// </summary>
    public sealed class DialogueStageLayout
    {
        public static readonly DialogueSide[] Sides = { DialogueSide.Left, DialogueSide.Center, DialogueSide.Right };

        private readonly Dictionary<DialogueSide, string> occupants = new();
        private readonly Dictionary<DialogueSide, float> brightness = new();

        public string LeftSpeaker => OccupantOf(DialogueSide.Left);
        public string RightSpeaker => OccupantOf(DialogueSide.Right);
        public string CenterSpeaker => OccupantOf(DialogueSide.Center);

        public string OccupantOf(DialogueSide side) => occupants.TryGetValue(side, out var id) ? id : null;

        public float BrightnessOf(DialogueSide side) => brightness.TryGetValue(side, out var b) ? b : 1f;

        /// <summary>말하는 자리. 서술 줄(화자 없음)은 null.</summary>
        public DialogueSide? Apply(DialogueLineData line)
        {
            var id = line.SpeakerId;
            if (string.IsNullOrEmpty(id)) return null;
            if (TryFind(id, out var stood)) return stood;

            DialogueSide side;
            if (line.HasTag(DialogueTags.Left)) side = DialogueSide.Left;
            else if (line.HasTag(DialogueTags.Right)) side = DialogueSide.Right;
            else if (line.HasTag(DialogueTags.Center)) side = DialogueSide.Center;
            else side = LeftSpeaker == null ? DialogueSide.Left : DialogueSide.Right;

            Place(side, id, 1f);
            return side;
        }

        /// <summary>대사 없이 세운다. brightness01 = 원래 색이 보이는 정도.</summary>
        public void Stand(DialogueSide side, string id, float brightness01)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (TryFind(id, out var previous) && previous != side) Unstand(previous);
            Place(side, id, Mathf.Clamp01(brightness01));
        }

        public void Unstand(DialogueSide side)
        {
            occupants.Remove(side);
            brightness.Remove(side);
        }

        public void Reset()
        {
            occupants.Clear();
            brightness.Clear();
        }

        private void Place(DialogueSide side, string id, float value)
        {
            occupants[side] = id;
            brightness[side] = value;
        }

        private bool TryFind(string id, out DialogueSide side)
        {
            foreach (var pair in occupants)
            {
                if (pair.Value != id) continue;
                side = pair.Key;
                return true;
            }
            side = default;
            return false;
        }
    }
}
