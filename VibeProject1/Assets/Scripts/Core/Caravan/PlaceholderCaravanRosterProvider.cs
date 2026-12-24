using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 상행 관리 데이터 시스템이 아직 없어, 배치 UI 팔레트·전투·시설 화면이 함께 쓰는 임시 로스터 제공자. 실제 데이터 시스템이 생기면
    /// 대체된다.
    /// - 용병: 캐릭터 카탈로그에서 직업별 테이블 순서 앞 2명으로 시작하고, 고용할 때마다 늘어난다(Docs/기획/시스템/53번, 설계 54번 §4.2).
    /// - 마차·시설: 마차·시설 카탈로그에서 종류별 첫 행 1개로 시작하고, 마구간 구매로 늘어난다(기획 55번, 설계 56번 §4).
    ///   전투에서 파괴된 마차는 정산이 보유 목록에서 제거한다(기획 77번 §3-8, 설계 79번 §5.2).
    ///   개체 Id는 장부(OwnedCaravanAssetRegistry)가 발급한다 - 같은 종류를 여러 대 가질 수 있다(기획 80번 §3-3, 설계 81번 §5.1).
    /// 로스터 목록은 소비자(정비창 팔레트)가 열릴 때마다 다시 읽으므로 추가 통지가 필요 없다 - 시설 화면만 변경 이벤트를 구독한다.
    /// 목록은 항상 "용병(캐릭터 테이블 순) → 마차 → 시설(각각 보유 순)"으로 다시 채운다. 팔레트가 첫 등장 순서로 줄을 만들기
    /// 때문에, 추가 위치를 따로 계산하지 않고 테이블 순서로 재구성하는 편이 순서가 어긋날 여지가 없다. 같은 List 인스턴스를 비우고
    /// 다시 채워 이미 참조를 쥔 소비자도 최신 목록을 본다.
    /// </summary>
    public class PlaceholderCaravanRosterProvider : MonoBehaviour, ICaravanRosterProvider, IHiredCharacterRoster, IHiredCharacterRemover, IMercenaryClassIconReader, IOwnedCaravanAssetRoster, IOwnedCaravanAssetRemover, ICaravanAssetIconReader, INewGameReset, IManagedComponent
    {
        // 기획 53번 §3.2 확정값 - 직업당 시작 보유 인원(테이블 순서 앞에서부터).
        private const int StartingCharactersPerClass = 2;
        // 오프닝 없이 Hub·Field·Bootstrap에서 바로 시작할 때 함께 있는 네임드(기획 156 §3.7). 새 게임은 명단을 비우므로 합류 이벤트와 겹치지 않는다.
        private static readonly string[] StartingNamedCharacterIds = { "ifine" };
        // 기획 55번 §3 확정값 - 마차·시설 종류별 시작 보유 수(테이블 순서 앞에서부터).
        private const int StartingAssetsPerKind = 1;
        // 로스터 목록의 마차·시설 순서(카탈로그 목록 순서와 같다).
        private static readonly FormationUnitKind[] AssetKindOrder = { FormationUnitKind.Wagon, FormationUnitKind.Facility };

        // 직업·마차 종류 아이콘은 유닛 시각 정의(라이브러리 항목)의 아이콘 에셋을 읽는다(설계 130 §6.3) - 예전 인스펙터 아이콘 필드 5개를 대체.
        // DI로 받는다(설계 130 검진 8번) - 없으면(옛 씬·EditMode) 아이콘 없음.
        private IUnitVisualReader visualReader = UnitArtSource.None;
        private IUnitVisualReader VisualSource => visualReader;

        private readonly List<IFormationUnit> roster = new();
        private readonly Dictionary<string, IFormationUnit> ownedById = new();
        private readonly Dictionary<string, int> hiredCountByClass = new();
        // 마차·시설 개체 장부 - 발급 Id·종류 매핑·보유 순서·번호(설계 81번 §5.1). ownedById(Dictionary)에는 순서가 없어 따로 둔다.
        private readonly OwnedCaravanAssetRegistry assetRegistry = new();
        private ICharacterCatalogReader characterCatalog;
        private ICaravanAssetCatalogReader assetCatalog;

        public event Action OnHiredChanged;
        public event Action OnOwnedChanged;
        public event Action RosterChanged;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<ICaravanRosterProvider>(this);
            registrar.Register<IHiredCharacterRoster>(this);
            registrar.Register<IHiredCharacterRemover>(this);
            registrar.Register<IMercenaryClassIconReader>(this);
            registrar.Register<IOwnedCaravanAssetRoster>(this);
            registrar.Register<IOwnedCaravanAssetReader>(this);
            registrar.Register<IOwnedCaravanAssetRemover>(this);
            registrar.Register<ICaravanAssetIconReader>(this);
        }

        // registrar가 null이면(EditMode 테스트) 카탈로그 없이 빈 로스터로 시작한다.
        public void ResolveDependencies(IDependencyResolver registrar)
        {
            ownedById.Clear();
            hiredCountByClass.Clear();
            assetRegistry.Clear();

            characterCatalog = null;
            assetCatalog = null;
            visualReader = UnitArtSource.None;
            if (registrar != null)
            {
                // 시작 보유 유닛의 아이콘을 만들기 전에 먼저 받는다.
                if (registrar.TryResolve<IUnitVisualReader>(out var reader)) visualReader = reader;
                if (!registrar.TryResolve(out characterCatalog))
                {
                    Debug.LogWarning($"{nameof(PlaceholderCaravanRosterProvider)}: {nameof(ICharacterCatalogReader)}가 없어 용병 없이 시작한다(Tools > Game > Build Bootstrap Scene).");
                }
                if (!registrar.TryResolve(out assetCatalog))
                {
                    Debug.LogWarning($"{nameof(PlaceholderCaravanRosterProvider)}: {nameof(ICaravanAssetCatalogReader)}가 없어 마차·시설 없이 시작한다(Tools > Game > Build Bootstrap Scene).");
                }
            }

            AddStartingCharacters();
            AddStartingAssets();
            RebuildRoster();
            // 이 시점 이전에 먼저 해결된 구독자(상단 물류품 저장소 등)도 시작 보유분을 받도록 알린다 - DI 해결 순서와 무관하게
            // 동기화되게 하기 위함이다(설계 64번 §5).
            RaiseOwnedChanged();
        }

        // 새 게임(설계 141 §4.2) - 시작 보유분 없이 빈 상단. 마차가 빠지면 무역품 섹션도 빠진다(무역품을 먼저 비운다 - NewGameResetOrders).
        public int NewGameResetOrder => NewGameResetOrders.Default;

        public void ResetForNewGame()
        {
            ownedById.Clear();
            hiredCountByClass.Clear();
            assetRegistry.Clear();
            RebuildRoster();
            RaiseHiredChanged();
            RaiseOwnedChanged();
        }

        public IReadOnlyList<IFormationUnit> GetRoster() => roster;

        // 고용·보유 계약 구독자(정비창·상단 물류품 저장소)와 목록만 읽는 구독자(재화 HUD)에게 같은 변경을 함께 알린다(설계 101번 §4.1).
        private void RaiseHiredChanged()
        {
            OnHiredChanged?.Invoke();
            RosterChanged?.Invoke();
        }

        private void RaiseOwnedChanged()
        {
            OnOwnedChanged?.Invoke();
            RosterChanged?.Invoke();
        }

        public bool IsHired(string characterId) => characterCatalog != null && characterCatalog.TryGet(characterId, out _) && ownedById.ContainsKey(characterId);

        public int CountHiredOfClass(string mercenaryClass) => hiredCountByClass.TryGetValue(mercenaryClass, out var count) ? count : 0;

        public bool TryAddHired(string characterId)
        {
            if (!TryOwnCharacter(characterId)) return false;

            RebuildRoster();
            RaiseHiredChanged();
            return true;
        }

        // 상행 종료 처리가 사망자를 뺄 때만 쓴다(설계 81번 §6.3). 마차·시설은 이 경로로 빠지지 않는다(TryRemoveOwned). 직업별 카운트도 함께 줄인다.
        public bool TryRemoveHired(string characterId)
        {
            if (characterId == null || !ownedById.TryGetValue(characterId, out var unit) || unit is not PlaceholderMercenaryUnit mercenary) return false;

            ownedById.Remove(characterId);
            hiredCountByClass[mercenary.Class] = CountHiredOfClass(mercenary.Class) - 1;
            RebuildRoster();
            RaiseHiredChanged();
            return true;
        }

        public int CountOwnedOfKind(FormationUnitKind kind) => assetRegistry.Count(kind);

        public IReadOnlyList<string> GetOwnedIds(FormationUnitKind kind) => assetRegistry.GetIds(kind);

        public bool TryGetOwned(string instanceId, out OwnedCaravanAsset asset)
        {
            asset = default;
            if (assetCatalog == null || !assetRegistry.TryGetKindId(instanceId, out var kindId) || !assetCatalog.TryGet(kindId, out var profile)) return false;
            asset = new OwnedCaravanAsset(instanceId, profile, assetRegistry.NumberOf(instanceId));
            return true;
        }

        public bool TryAddOwned(string kindId, out string instanceId)
        {
            if (!TryOwnAsset(kindId, out instanceId)) return false;

            RebuildRoster();
            RaiseOwnedChanged();
            return true;
        }

        // 마차·시설만 제거한다 - 용병 해고는 이 경로의 범위가 아니다. 보유 목록 변경 이벤트로 상단 물류품 저장소가 섹션을 함께 제거한다.
        public bool TryRemoveOwned(string id)
        {
            if (assetCatalog == null || !assetRegistry.Remove(id)) return false;

            ownedById.Remove(id);
            RebuildRoster();
            RaiseOwnedChanged();
            return true;
        }

        public Sprite GetClassIcon(string mercenaryClass) => VisualSource.IconOf(mercenaryClass);

        public Sprite GetKindIcon(FormationUnitKind kind) =>
            kind is FormationUnitKind.Wagon or FormationUnitKind.Facility ? VisualSource.IconOf(kind.ToString()) : null;

        private void AddStartingCharacters()
        {
            if (characterCatalog == null) return;

            foreach (var profile in characterCatalog.All)
            {
                // 이벤트 전용 캐릭터는 직업별 시작 인원으로 세지 않는다 - 바로 시작할 때 함께 있을 네임드는 아래에서 따로 넣는다.
                if (profile.ExcludedFromHiring || CountHiredOfClass(profile.MercenaryClass) >= StartingCharactersPerClass) continue;
                TryOwnCharacter(profile.CharacterId);
            }
            foreach (var id in StartingNamedCharacterIds) TryOwnCharacter(id);
        }

        private void AddStartingAssets()
        {
            if (assetCatalog == null) return;

            foreach (var profile in assetCatalog.All)
            {
                if (CountOwnedOfKind(profile.Kind) >= StartingAssetsPerKind) continue;
                TryOwnAsset(profile.Id, out _);
            }
        }

        private bool TryOwnCharacter(string characterId)
        {
            if (characterCatalog == null || ownedById.ContainsKey(characterId)) return false;
            if (!characterCatalog.TryGet(characterId, out var profile)) return false;

            // 고용 후보에 나오지 않는 이벤트 전용 캐릭터 = 네임드(기획 156 §3.6) - 범용 용병과 달리 직업명 대신 이름으로 보인다.
            var isNamed = profile.ExcludedFromHiring;
            ownedById[characterId] = new PlaceholderMercenaryUnit(profile.CharacterId, isNamed ? profile.Name : profile.ClassLabel, GetClassIcon(profile.MercenaryClass), profile.MercenaryClass, isNamed);
            hiredCountByClass[profile.MercenaryClass] = CountHiredOfClass(profile.MercenaryClass) + 1;
            return true;
        }

        // 개체 Id는 장부가 발급한다(설계 81번 §5.1). 표시명은 종류명 - 팔레트 카테고리 이름으로 쓰인다. 개체 이름은 정보 패널이 InstanceName으로 읽는다.
        private bool TryOwnAsset(string kindId, out string instanceId)
        {
            instanceId = null;
            if (assetCatalog == null || kindId == null || !assetCatalog.TryGet(kindId, out var profile)) return false;

            var id = assetRegistry.Add(kindId, profile.Kind);
            ownedById[id] = new CaravanAssetFormationUnit(id, profile.KindLabel, GetKindIcon(profile.Kind), profile.Kind, profile.AreaShape,
                () => TryGetOwned(id, out var asset) ? OwnedCaravanAssetNames.Format(asset) : profile.Name);
            instanceId = id;
            return true;
        }

        private void RebuildRoster()
        {
            roster.Clear();
            if (characterCatalog != null)
            {
                foreach (var profile in characterCatalog.All)
                {
                    if (ownedById.TryGetValue(profile.CharacterId, out var unit)) roster.Add(unit);
                }
            }
            foreach (var kind in AssetKindOrder)
            {
                foreach (var id in assetRegistry.GetIds(kind)) roster.Add(ownedById[id]);
            }
        }
    }
}
