using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 배틀 테스트 씬 유닛 팔레트의 드래그 가능한 아이콘 하나 - 아군 직업 또는 적 타입 중 하나를
    /// 나타낸다. FormationUnitIconView와 같은 "드래그 이벤트를 델리게이트로 위임" 패턴이지만, 이
    /// 아이콘의 소비자는 BattleTestUnitPaletteView 하나뿐이라 SetHandlers 인자를 3개로 단순화했다
    /// (클릭 처리 자체가 필요 없음).
    /// 표시는 그림 자리다(설계 130, 사용자 확정 "배틀 테스트 전부 그림") - 그림이 있으면 대기 첫 프레임 정지, 없으면 그림 대체 도형.
    /// 종류만 인스톨러가 직렬화하고, 그림은 Play 때 유닛 시각 정의에서 읽는다(인스톨러에 도형 대응을 다시 적지 않게).
    /// </summary>
    public class BattleTestPaletteIconView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Image iconImage;
        // 옛 씬(그림 자식 없음)이면 null - 대체 도형만.
        [SerializeField] private UnitArtImageView artView;
        // BindAlly/BindEnemy는 런타임이 아니라 에디터 인스톨러(BattleTestSceneInstaller)가 씬 저장
        // 시점에 호출한다(FormationUnitIconView.Bind와 다른 점 - 그쪽은 매 Play마다 런타임에 호출돼
        // 직렬화가 필요 없다). 자동 프로퍼티({ get; private set; })는 백킹 필드가 [SerializeField]가
        // 아니라 씬 저장/Play 진입 시 사라진다 - 실제로 이 문제 때문에 Play 모드에서 모든 아이콘이
        // 기본값(IsAlly=false, MercenaryClass/EnemyType=0번째 값)으로 리셋되는 버그가 있었다.
        [SerializeField] private bool isAlly;
        [SerializeField] private string mercenaryClass;
        [SerializeField] private string enemyType;

        // 진영별로 갈라진 직렬화 필드(씬 저장 호환)를 통일 식별자로 바꿔 주는 유일한 지점 - 소비자는
        // 진영 분기 없이 이 값만 쓴다(Docs/설계/28번).
        public BattleTestUnitKind Kind => isAlly ? BattleTestUnitKind.Ally(mercenaryClass) : BattleTestUnitKind.Enemy(enemyType);
        // 드래그 고스트가 같은 그림을 그린다.
        public UnitArtVisual Art { get; private set; }

        private Action<BattleTestPaletteIconView, PointerEventData> onBeginDrag;
        private Action<PointerEventData> onDrag;
        private Action<PointerEventData> onEndDrag;

        public void BindAlly(string unitClass)
        {
            isAlly = true;
            mercenaryClass = unitClass;
        }

        public void BindEnemy(string type)
        {
            isAlly = false;
            enemyType = type;
        }

        /// <summary>Play 때 팔레트가 부른다. 키 = 아군 직업·적 타입(라이브러리 항목 키와 같다).</summary>
        public void ShowArt(IUnitVisualReader source)
        {
            Art = source.ArtOf(isAlly ? mercenaryClass : enemyType);
            if (Art.HasArt && artView != null)
            {
                artView.ShowFirstFrame(Art.Controller, Art.Facings, Art.Rig);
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
            Art.ApplyPlaceholderTo(iconImage, null);
        }

        public void SetHandlers(
            Action<BattleTestPaletteIconView, PointerEventData> beginDragHandler,
            Action<PointerEventData> dragHandler,
            Action<PointerEventData> endDragHandler)
        {
            onBeginDrag = beginDragHandler;
            onDrag = dragHandler;
            onEndDrag = endDragHandler;
        }

        public void OnBeginDrag(PointerEventData eventData) => onBeginDrag?.Invoke(this, eventData);

        public void OnDrag(PointerEventData eventData) => onDrag?.Invoke(eventData);

        public void OnEndDrag(PointerEventData eventData) => onEndDrag?.Invoke(eventData);
    }
}
