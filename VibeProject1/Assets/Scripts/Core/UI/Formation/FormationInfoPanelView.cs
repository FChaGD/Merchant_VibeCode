using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 배치 UI의 정보 패널. 팔레트/그리드에서 클릭으로 선택된 유닛의 정보를 표시한다.
    /// 구체적으로 표시할 데이터 필드는 캐릭터/마차/시설 데이터 모델 설계 이후 확장한다.
    /// 유닛 표시는 그림 자리다(설계 130 §6.4, 사용자 확정) - 그림이 있으면 대기 첫 프레임 정지, 없으면 그림 대체 도형. 팔레트(아이콘 에셋)와 다르다.
    /// </summary>
    public class FormationInfoPanelView : MonoBehaviour
    {
        private static readonly Color HiddenIconColor = new(1f, 1f, 1f, 0f);

        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text nameText;
        // 옛 씬(그림 자식·라이브러리 미배선)이면 null - 아이콘 에셋 그대로.
        [SerializeField] private UnitArtImageView artView;
        // 유닛 시각 정의(설계 130 검진 8번) - 편집기가 넘긴다.
        private IUnitVisualReader visualReader = UnitArtSource.None;

        public void SetVisualReader(IUnitVisualReader reader) => visualReader = reader ?? UnitArtSource.None;

        public void Show(IFormationUnit unit)
        {
            if (unit == null)
            {
                Clear();
                return;
            }

            ShowArt(unit);

            if (nameText != null)
            {
                // 마차·시설은 개체 이름(n번 이름, 설계 81번 §5.3), 나머지는 기존 표시명.
                nameText.text = unit is IInstanceNamedUnit named ? named.InstanceName : unit.DisplayName;
            }
        }

        public void Clear()
        {
            if (artView != null) artView.Clear();

            if (iconImage != null)
            {
                iconImage.enabled = false;
            }

            if (nameText != null)
            {
                nameText.text = string.Empty;
            }
        }

        private void ShowArt(IFormationUnit unit)
        {
            var art = visualReader.ArtOf(UnitVisualKey.Of(unit));
            if (art.HasArt && artView != null)
            {
                artView.ShowFirstFrame(art.Controller, art.Facings, art.Rig);
                if (artView.IsShowing)
                {
                    if (iconImage != null) iconImage.enabled = false;
                    return;
                }
            }
            else if (artView != null)
            {
                artView.Clear();
            }
            art.ApplyPlaceholderTo(iconImage, unit.Icon);
        }
    }
}
