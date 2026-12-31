using System;
using System.Collections;

namespace Game.Core
{
    /// <summary>이벤트 진행자가 효과 명령에 주는 진행 수단 - 결과 줄 대기·정리 화면·전투 요청.</summary>
    public interface IEventEffectHost
    {
        /// <summary>이벤트가 진행 중인지 - 도주·패배로 끝나면 대기 중인 명령이 빠져나온다.</summary>
        bool IsRunning { get; }
        void PresentResult(string text, Action onDone);
        bool TryShowCargoRecovery(Action onDone);
        /// <summary>전투 요청. 승리로 돌아오면 onVictory - 도주·패배는 진행자가 이벤트를 끝낸다.</summary>
        void RequestBattle(Action onVictory);
    }

    /// <summary>효과 단위 묶음 - 전부 선택적이다(없으면 그 명령만 경고 후 건너뜀).</summary>
    public sealed class EventEffectServices
    {
        public IGoldEventAdjuster Gold;
        public EventCargoGoods Goods;
        /// <summary>개인 물품 지급(설계 140 §4).</summary>
        public EventPersonalItems Personal;
        /// <summary>마차 지급(설계 141 §6).</summary>
        public EventWagonGrants Wagons;
        public EventRosterEffects Roster;
        /// <summary>사망 가능 여부 변경(기획 156 §3.4).</summary>
        public ICharacterMortality Mortality;
        public ISessionState Session;
        public ITripClockAdjuster Clock;
        public EventRoadDifficultyEffects Road;
        /// <summary>휴식 강제 종료(설계 109 §5.4) - 휴식 맥락에서만 채운다.</summary>
        public IRestEndRequest RestEnd;
        /// <summary>휴식 이벤트 기록 문구(설계 109 §5.4) - 휴식 맥락에서만 채운다.</summary>
        public IRestLogWriter RestLog;
        public Action<string> Warn = _ => { };
    }

    /// <summary>휴식 이벤트가 그날 휴식을 끝내 달라고 요청한다(설계 109 §5.4). 대본은 끝까지 계속하고, 휴식 진행자가 이벤트 끝에 읽는다.</summary>
    public interface IRestEndRequest
    {
        void RequestEnd();
    }

    /// <summary>휴식 이벤트가 이벤트 기록에 남길 결과 문구를 넘긴다(설계 109 §5.4). 이벤트 화면에는 띄우지 않는다.</summary>
    public interface IRestLogWriter
    {
        void AddLog(string text);
    }

    /// <summary>
    /// 효과 명령·잠김 조건 함수(설계 89 §5.1·§5.3)의 Yarn 등록과 실행. 명령은 IEnumerator를 돌려 Yarn이 끝날 때까지 기다리게 한다(IEnumerator 반환 =
    /// 코루틴 명령) - 효과 적용 → 결과 줄 → 클릭을 한 명령 안에서 끝내야 대본 순서와 화면이 어긋나지 않는다. 실행 불가(없는 Id·미연결 서비스·잘못된 인자)는
    /// 경고 후 건너뛰고 대본은 계속한다. 대기는 이벤트가 끝나면(도주·패배) 빠져나온다 - 남은 코루틴이 다음 이벤트를 기다리지 않게.
    /// 이름·인자 형식은 EventCommandSpecs와 같아야 한다(EditMode 테스트가 확인).
    /// </summary>
    public sealed class EventEffectCommands
    {
        public const string QuietOption = "quiet";

        private static readonly EventEffectServices NoServices = new();

        private readonly Func<EventEffectServices> servicesOf;
        private readonly IEventEffectHost host;

        public EventEffectCommands(EventEffectServices services, IEventEffectHost host) : this(() => services, host) { }

        /// <summary>
        /// 서비스를 명령 실행 때마다 읽는다 - 명령은 실행기에 한 번만 등록하지만 서비스 묶음은 맥락(상행·휴식)마다 다르다(라우터, 설계 109 §5.1).
        /// </summary>
        public EventEffectCommands(Func<EventEffectServices> servicesOf, IEventEffectHost host)
        {
            this.servicesOf = servicesOf;
            this.host = host;
        }

        private EventEffectServices Services => servicesOf() ?? NoServices;

        public void Register(IDialogueCommandRegistry registry)
        {
            registry.AddCommand(EventCommandSpecs.Battle, (Func<IEnumerator>)Battle);
            registry.AddCommand(EventCommandSpecs.Gold, (Func<int, IEnumerator>)Gold);
            registry.AddCommand(EventCommandSpecs.GoodsAdd, (Func<string, int, IEnumerator>)GoodsAdd);
            registry.AddCommand(EventCommandSpecs.GoodsRemove, (Func<string, int, IEnumerator>)GoodsRemove);
            registry.AddCommand(EventCommandSpecs.Delay, (Func<float, IEnumerator>)Delay);
            registry.AddCommand(EventCommandSpecs.Difficulty, (Func<int, string, int, IEnumerator>)Difficulty);
            registry.AddCommand(EventCommandSpecs.Join, (Func<string, int, string, IEnumerator>)Join);
            registry.AddCommand(EventCommandSpecs.CanDie, (Func<string, string, IEnumerator>)CanDie);
            registry.AddCommand(EventCommandSpecs.Leave, (Func<string, IEnumerator>)Leave);
            registry.AddCommand(EventCommandSpecs.RestEnd, (Func<IEnumerator>)RestEnd);
            registry.AddCommand(EventCommandSpecs.RestLog, (Func<string, IEnumerator>)RestLog);
            registry.AddCommand(EventCommandSpecs.PersonalAdd, (Func<string, int, IEnumerator>)PersonalAdd);
            registry.AddCommand(EventCommandSpecs.WagonAdd, (Func<string, IEnumerator>)WagonAdd);
            registry.AddCommand(EventCommandSpecs.Notice, (Func<string, IEnumerator>)Notice);
            registry.AddFunction(EventCommandSpecs.GoldFunction, (Func<int>)OwnedGold);
            registry.AddFunction(EventCommandSpecs.GoodsFunction, (Func<string, int>)GoodsCount);
            registry.AddFunction(EventCommandSpecs.HiredFunction, (Func<string, bool>)IsHired);
        }

        public IEnumerator Battle()
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            var won = false;
            host.RequestBattle(() => won = true);
            while (!won && host.IsRunning) yield return null;
        }

        public IEnumerator Gold(int amount)
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (Services.Gold == null)
            {
                Services.Warn("<<gold>>: 골드 서비스가 없다 - 건너뜀");
                yield break;
            }
            if (amount == 0) yield break;
            var actual = amount > 0 ? Services.Gold.Gain(amount) : -Services.Gold.LoseUpTo(-amount);
            // 잃는 효과인데 가진 골드가 없으면 「골드 +0」이 아니라 없음 줄(설계 89 §5.1, 2026-10-16 검진).
            yield return Show(amount < 0 && actual == 0 ? EventEffectFormat.NoGoldLost : EventEffectFormat.Gold(actual));
        }

        public IEnumerator GoodsAdd(string itemId, int count)
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (Services.Goods == null || count <= 0)
            {
                Services.Warn($"<<goods_add {itemId} {count}>>: 실행 불가 - 건너뜀");
                yield break;
            }
            if (!Services.Goods.TryAdd(itemId, count, out var name, out var staged))
            {
                Services.Warn($"<<goods_add>>: 없는 품목 '{itemId}' - 건너뜀");
                yield break;
            }
            // 결과 줄을 먼저 보인다 - 정리 화면에서 버린 뒤에 획득 문구가 뜨면 부자연스럽다(설계 89 §5.1, 2026-10-16 보완 검진).
            yield return Show(EventEffectFormat.GoodsGained(name, count));
            if (staged <= 0 || !host.IsRunning) yield break;
            var done = false;
            if (host.TryShowCargoRecovery(() => done = true))
            {
                while (!done && host.IsRunning) yield return null;
            }
            else
            {
                Services.Warn("<<goods_add>>: 정리 화면이 없어 넘친 무역품이 임시 보관에 남는다(Tools > Game > Build Field Scene).");
            }
        }

        public IEnumerator PersonalAdd(string itemId, int count = 1)
        {
            if (!host.IsRunning) yield break;
            if (Services.Personal == null || count <= 0)
            {
                Services.Warn($"<<personal_add {itemId} {count}>>: 실행 불가 - 건너뜀");
                yield break;
            }
            if (!Services.Personal.TryAdd(itemId, count, out var name, out var placed))
            {
                Services.Warn($"<<personal_add>>: 없는 품목 '{itemId}' - 건너뜀");
                yield break;
            }
            if (placed < count) Services.Warn($"<<personal_add {itemId} {count}>>: 개인 물품 자리가 부족해 {count - placed}개를 넣지 못했다.");
            if (placed > 0) yield return Show(EventEffectFormat.PersonalGained(name, placed));
        }

        public IEnumerator WagonAdd(string kindId)
        {
            if (!host.IsRunning) yield break;
            if (Services.Wagons == null)
            {
                Services.Warn($"<<wagon_add {kindId}>>: 실행 불가 - 건너뜀");
                yield break;
            }
            if (!Services.Wagons.TryAdd(kindId, out var name))
            {
                Services.Warn($"<<wagon_add>>: 없는 마차 종류 '{kindId}' - 건너뜀");
                yield break;
            }
            yield return Show(EventEffectFormat.WagonGained(name));
        }

        public IEnumerator GoodsRemove(string target, int count)
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (Services.Goods == null || count <= 0)
            {
                Services.Warn($"<<goods_remove {target} {count}>>: 실행 불가 - 건너뜀");
                yield break;
            }
            if (target == EventCargoGoods.RandomTarget)
            {
                yield return Show(EventEffectFormat.GoodsLost(Services.Goods.RemoveRandom(count)));
                yield break;
            }
            if (!Services.Goods.TryRemove(target, count, out var name, out var removed))
            {
                Services.Warn($"<<goods_remove>>: 없는 품목 '{target}' - 건너뜀");
                yield break;
            }
            yield return Show(removed > 0 ? EventEffectFormat.GoodsLost(name, removed) : EventEffectFormat.GoodsNoneLost(name));
        }

        public IEnumerator Delay(float seconds)
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (seconds > 0f)
            {
                if (Services.Session == null)
                {
                    Services.Warn("<<delay>>: 상행 시계가 없다 - 건너뜀");
                    yield break;
                }
                Services.Session.ExtendDuration(seconds);
                yield return Show(EventEffectFormat.Delayed(seconds));
            }
            else if (seconds < 0f)
            {
                if (Services.Clock == null)
                {
                    Services.Warn("<<delay>>: 상행 시계 조정이 없다 - 건너뜀");
                    yield break;
                }
                yield return Show(EventEffectFormat.Shortened(Services.Clock.ShortenDuration(-seconds)));
            }
        }

        public IEnumerator Difficulty(int change, string mode, int days = 0)
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (Services.Road == null || !Services.Road.TryApply(change, mode, days, out var text))
            {
                Services.Warn($"<<difficulty {change} {mode} {days}>>: 실행 불가(진행 중 구간 없음·잘못된 방식) - 건너뜀");
                yield break;
            }
            yield return Show(text);
        }

        /// <summary>hp = 0이면 지정 없음(최대 HP로 합류, 설계 147 §8). option이 quiet면 결과 줄을 내지 않는다.</summary>
        public IEnumerator Join(string characterId, int hp = 0, string option = "")
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (Services.Roster == null)
            {
                Services.Warn("<<join>>: 고용 명단이 없다 - 건너뜀");
                yield break;
            }
            var result = Services.Roster.Join(characterId, hp);
            if (result != RosterEffectResult.Done)
            {
                Services.Warn($"<<join {characterId}>>: {result} - 건너뜀");
                yield break;
            }
            if (option == QuietOption) yield break;
            yield return Show(EventEffectFormat.Joined(Services.Roster.NameOf(characterId)));
        }

        public IEnumerator Leave(string characterId)
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (Services.Roster == null)
            {
                Services.Warn("<<leave>>: 고용 명단이 없다 - 건너뜀");
                yield break;
            }
            var name = Services.Roster.NameOf(characterId);
            var result = Services.Roster.Leave(characterId);
            if (result != RosterEffectResult.Done)
            {
                Services.Warn($"<<leave {characterId}>>: {result} - 건너뜀");
                yield break;
            }
            yield return Show(EventEffectFormat.Left(name));
        }

        public IEnumerator CanDie(string characterId, string value)
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (Services.Mortality == null || !TryParseBool(value, out var canDie))
            {
                Services.Warn($"<<can_die {characterId} {value}>>: 실행 불가 - 건너뜀");
                yield break;
            }
            Services.Mortality.SetCanDie(characterId, canDie);
        }

        // Yarn 컴파일러가 true/false를 대소문자 다르게 넘길 수 있어 bool.TryParse(대소문자 무시)를 쓴다.
        public static bool TryParseBool(string text, out bool value) => bool.TryParse(text, out value);

        public IEnumerator RestEnd()
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (Services.RestEnd == null)
            {
                Services.Warn("<<rest_end>>: 휴식 맥락이 아니다 - 건너뜀");
                yield break;
            }
            Services.RestEnd.RequestEnd();
            yield return Show(EventEffectFormat.RestEnded);
        }

        public IEnumerator RestLog(string text)
        {
            if (!host.IsRunning) yield break;   // 도주·패배로 끝난 이벤트의 흘려보내는 대본 - 효과 없음
            if (Services.RestLog == null)
            {
                Services.Warn("<<rest_log>>: 휴식 맥락이 아니다 - 건너뜀");
                yield break;
            }
            Services.RestLog.AddLog(text);
        }

        public IEnumerator Notice(string text) => Show(text);

        public int OwnedGold() => Services.Gold?.OwnedGold ?? 0;
        public int GoodsCount(string itemId) => Services.Goods?.CountOf(itemId) ?? 0;
        public bool IsHired(string characterId) => Services.Roster != null && Services.Roster.IsHired(characterId);

        private IEnumerator Show(string text)
        {
            if (string.IsNullOrEmpty(text) || !host.IsRunning) yield break;
            var done = false;
            host.PresentResult(text, () => done = true);
            while (!done && host.IsRunning) yield return null;
        }
    }
}
