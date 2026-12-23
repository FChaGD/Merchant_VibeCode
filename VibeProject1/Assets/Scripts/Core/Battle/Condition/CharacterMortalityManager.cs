using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 캐릭터 사망 가능 여부 관리(기획 156 §3.4). 시작값은 캐릭터 테이블(CannotDie)이고 대본이 바꾼 값만 여기 보관한다 - 테이블을 복사해 두지 않아
    /// 테이블이 바뀌어도 어긋나지 않는다. HP 저장소와 나눈 이유: HP 기록은 명단에서 빠지면 지워지지만, 이 값은 이탈했다 돌아와도 이어져야 한다.
    /// </summary>
    public class CharacterMortalityManager : MonoBehaviour, ICharacterMortality, INewGameReset, IManagedComponent
    {
        private readonly Dictionary<string, bool> overrides = new();
        private ICharacterCatalogReader catalog;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<ICharacterMortality>(this);
            registrar.Register<ICharacterMortalityReader>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            registrar.TryResolve(out ICharacterCatalogReader resolved);
            if (resolved == null) Debug.LogWarning($"{nameof(CharacterMortalityManager)}: {nameof(ICharacterCatalogReader)}가 없어 모든 캐릭터를 사망 가능으로 본다(Tools > Game > Build Bootstrap Scene).");
            Initialize(resolved);
        }

        /// <summary>DI 없이 의존성을 넣는다(테스트용 겸 ResolveDependencies 공용 경로).</summary>
        public void Initialize(ICharacterCatalogReader characterCatalog)
        {
            catalog = characterCatalog;
            overrides.Clear();
        }

        public bool CanDie(string characterId)
        {
            if (characterId == null) return true;
            if (overrides.TryGetValue(characterId, out var canDie)) return canDie;
            return catalog == null || !catalog.TryGet(characterId, out var profile) || !profile.CannotDie;
        }

        public void SetCanDie(string characterId, bool canDie) => overrides[characterId] = canDie;

        public int NewGameResetOrder => NewGameResetOrders.Default;

        public void ResetForNewGame() => overrides.Clear();
    }
}
