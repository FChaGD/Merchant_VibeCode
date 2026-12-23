using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Core
{
    /// <summary>
    /// 효과 명령 라우터를 Bootstrap 수명에 붙인다(설계 109 §5.1) - 라우터 등록과 Yarn 명령 등록(한 번)만 한다. 상행·휴식 공용 서비스(골드·무역품·명단)
    /// 조립은 정적 함수로 둔다: 각 진행자 껍데기가 자기 ResolveDependencies 시점에 자기 resolver로 부르면 매니저 간 초기화 순서에 묶이지 않는다.
    /// </summary>
    public class EventEffectCommandHub : MonoBehaviour, IManagedComponent
    {
        private readonly EventEffectCommandRouter router = new(message => Debug.LogWarning(message));
        // 무대 연출 명령(설계 140 §5.2)도 같은 실행기에 한 번 등록한다 - 효과 명령과 등록 시점·중복 방지 조건이 같다.
        private readonly DialogueStageCommandRouter stageRouter = new(message => Debug.LogWarning(message));
        // 오프닝 연출 명령(설계 141) - 같은 이유로 여기서 한 번 등록한다.
        private readonly OpeningStageCommandRouter openingRouter = new(message => Debug.LogWarning(message));
        // 획득 안내 경로(설계 145 §5.2) - 명령·진행자·씬이 공유하는 상주 라우터라 효과 라우터와 같은 자리에서 등록한다.
        private readonly AcquisitionNoticeHub noticeHub = new();
        // 이동 게이지 강조 명령(설계 145 §5.1) - 같은 이유로 여기서 한 번 등록한다.
        private readonly GaugePulseRouter gaugePulse = new();
        private IDialogueCommandRegistry registeredOn;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IEventEffectRouter>(router);
            registrar.Register<IDialogueStageRouter>(stageRouter);
            registrar.Register<IDialogueIntroBinder>(stageRouter);
            registrar.Register<IOpeningStageRouter>(openingRouter);
            registrar.Register<IAcquisitionNoticeSink>(noticeHub);
            registrar.Register<IAcquisitionNoticeBinder>(noticeHub);
            registrar.Register<IAcquisitionNoticeLineSignal>(noticeHub);
            registrar.Register<IGaugePulseBinder>(gaugePulse);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            if (!registrar.TryResolve(out IDialogueCommandRegistry commands))
            {
                Debug.LogWarning($"{nameof(EventEffectCommandHub)}: 대사 실행기가 없어 효과 명령을 등록하지 않는다(Tools > Game > Build Bootstrap Scene).");
                return;
            }
            if (commands == registeredOn) return;   // 같은 실행기에 같은 이름을 다시 등록하면 Yarn 오류
            router.Register(commands);
            stageRouter.Register(commands);
            openingRouter.Register(commands);
            gaugePulse.Register(commands);
            registeredOn = commands;
        }

        /// <summary>
        /// 상행·휴식 공용 효과 서비스(설계 109 §5.1). 맥락 전용 서비스(상행 시계·도로 난이도·휴식 종료)는 호출자가 더한다. 대상 저장소들은 Bootstrap
        /// 상주라 호출마다 묶음을 새로 만들어도 같은 인스턴스를 가리킨다.
        /// </summary>
        public static EventEffectServices CreateBaseServices(IDependencyResolver registrar)
        {
            registrar.TryResolve(out IGoldEventAdjuster gold);
            registrar.TryResolve(out ITradeGoodsInventoryRepository inventory);
            registrar.TryResolve(out IPersonalItemInventoryRepository personal);
            registrar.TryResolve(out ITradeGoodsCargoSettlement settlement);
            registrar.TryResolve(out IOwnedCaravanAssetRoster owned);
            registrar.TryResolve(out ICaravanAssetCatalogReader assetCatalog);
            registrar.TryResolve(out ICharacterMortality mortality);          // 사망 가능 여부(기획 156 §3.4)

            return new EventEffectServices
            {
                Gold = gold,
                Mortality = mortality,
                Personal = personal != null ? new EventPersonalItems(personal, personal) : null,
                Wagons = owned != null && assetCatalog != null
                    ? new EventWagonGrants(kind => assetCatalog.TryGet(kind, out var p) && p.Kind == FormationUnitKind.Wagon ? p.Name : null, kind => owned.TryAddOwned(kind, out _))
                    : null,
                Goods = inventory != null && settlement != null
                    ? new EventCargoGoods(inventory, settlement, id => gold != null && gold.IsGoldItem(id), n => Random.Range(0, n))
                    : null,
                Roster = CreateRosterEffects(registrar),
                Warn = message => Debug.LogWarning(message),
            };
        }

        /// <summary>상단 합류·이탈 처리. 이벤트 효과와 상단원 → 동행자 전환(PlayerTalkManager)이 같은 이탈 절차를 쓴다. 고용 명단이 없으면 null.</summary>
        public static EventRosterEffects CreateRosterEffects(IDependencyResolver registrar)
        {
            if (!registrar.TryResolve(out IHiredCharacterRoster roster)) return null;
            registrar.TryResolve(out ICharacterCatalogReader catalog);
            registrar.TryResolve(out IHiredCharacterRemover remover);
            registrar.TryResolve(out IFormationRepository formation);
            registrar.TryResolve(out IFieldFormationActivityRepository activities);
            registrar.TryResolve(out IUnitConditionRepository conditions);   // 합류 HP(설계 147 §8)
            // Hub에는 진행 중 배치 활동이 없어 "바쁨"은 상행에서만 참이 된다(설계 109 §5.6).
            return new EventRosterEffects(catalog, roster, remover, formation, id => activities != null && activities.IsUnitBusy(id), id => activities?.Cancel(id),
                conditions != null ? conditions.SetCurrentHp : null);
        }
    }
}
