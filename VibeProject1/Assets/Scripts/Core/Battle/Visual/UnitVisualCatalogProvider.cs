using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 유닛 시각 정의 라이브러리를 한 곳에서 들고 조회 서비스(IUnitVisualReader)로 등록한다(설계 130 검진 8번) - 라이브러리 에셋을 참조하는 곳은
    /// 이 컴포넌트 하나다. Bootstrap(실제 게임)과 BattleTest 씬(자체 DependencyManager)에 하나씩 두고 인스톨러가 라이브러리를 연결한다.
    /// 라이브러리가 비어 있으면(옛 씬) 조회는 전부 null - 표시 쪽이 기본 도형으로 대체한다.
    /// </summary>
    public class UnitVisualCatalogProvider : MonoBehaviour, IManagedComponent
    {
        [SerializeField] private UnitAnimatorLibrary library;

        public void RegisterSelf(IDependencyRegistrar registrar) => registrar.Register<IUnitVisualReader>(new UnitArtSource(library));

        public void ResolveDependencies(IDependencyResolver registrar)
        {
        }
    }
}
