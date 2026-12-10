using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 보유 유닛(용병) 개체별 HP·사망·자가 회복 상한을 보관한다(설계 15번, 147). IFormationUnit/IMercenaryUnit을
    /// 확장하지 않는 이유(ISP) - Formation UI는 전투 전용 가변 상태를 몰라도 되게 좁혀져 있다. unitId로 조회하는 별도 저장소로 분리해,
    /// 필요한 쪽만 참조한다. 회복 규칙은 여기 두지 않는다 - 계기 수신·계산은 CharacterRecoveryManager가 하고 이 저장소는 보관만 한다(설계 147 §3 B안).
    /// 상행 시작·종료 전원 리셋은 없다(기획 146 §3.1) - HP는 상행·마을을 가로질러 이어진다.
    /// </summary>
    public interface IUnitConditionRepository : IUnitConditionReader
    {
        /// <summary>전투 종료 시 호출한다. died=true면 currentHp는 무시하고 사망 처리한다. 살아 있으면 반영 뒤 BattleResultApplied를 낸다.</summary>
        void ApplyBattleResult(string unitId, float currentHp, bool died);

        /// <summary>
        /// (unitId, 전투 전 HP, 전투 후 HP). 전투 전 HP = 반영 직전 기록, 없으면 최대 HP - 전투 중엔 자가 회복이 멈추므로 전투 시작 HP와 같다.
        /// 저장소가 내는 이유: 전투 코드를 바꾸지 않고 회복 쪽이 "전투 전 HP"를 받게 하기 위해서다(설계 147 §4.1).
        /// </summary>
        event Action<string, float, float> BattleResultApplied;

        /// <summary>회복·합류 HP 기록. 0~최대 HP로 자른다.</summary>
        void SetCurrentHp(string unitId, float currentHp);

        bool TryGetRecoveryCap(string unitId, out float cap);
        void SetRecoveryCap(string unitId, float cap);
        void ClearRecoveryCap(string unitId);

        /// <summary>
        /// 보유 캐릭터 중 사망하지 않은 유닛 Id - 회복 대상 순회용. 정비창 미배치 포함.
        /// 내부 목록을 재사용하므로 다음 조회 때 내용이 바뀐다 - 순회 중 HP를 기록하는 소비자는 복사해서 쓴다(기록이 명단 변경을 부를 수 있다).
        /// </summary>
        IReadOnlyList<string> TrackedUnitIds { get; }

        /// <summary>스탯 테이블 최대 HP. 로스터에 없거나 테이블 행이 없으면 0.</summary>
        float GetMaxHp(string unitId);

        /// <summary>자기 회복 능력(퍼센트, 기획 146 §3.4). 로스터에 없거나 테이블 행이 없으면 0(경고 1회) - 자가 회복 없음.</summary>
        float GetSelfRecoveryRate(string unitId);

        /// <summary>기록이 있으면 그 값, 없으면 최대 HP.</summary>
        float GetCurrentHpOrMax(string unitId);
    }
}
