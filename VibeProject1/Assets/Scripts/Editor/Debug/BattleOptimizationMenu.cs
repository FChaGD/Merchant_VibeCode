using UnityEditor;

namespace Game.Core.Editor
{
    /// <summary>
    /// 전투 성능 개선(Docs/설계/172번)의 항목별 전환 메뉴 - 체크하면 새 방식. Play 중에 바꾸면 다음 전투(배틀 테스트는 리셋 후 시작)부터 적용된다.
    /// 재컴파일·Play 진입 때 정적 값이 초기화되므로 에디터 세션에 보관했다가 되돌린다. 에디터를 다시 켜면 모두 새 방식이다.
    /// </summary>
    [InitializeOnLoad]
    public static class BattleOptimizationMenu
    {
        private const string Root = "Tools/Game/Debug/Battle Optimization/";
        private const string RecognitionPath = Root + "Enemy Recognition";
        private const string MoraleWavePath = Root + "Morale Wave";
        private const string TickLimitPath = Root + "Tick Limit";
        private const string DepthSortingPath = Root + "Depth Sorting";
        private const string GpuTrailPath = Root + "Grass Trail (GPU)";
        private const string ViewPrewarmPath = Root + "Unit View Prewarm";
        private const string KeyPrefix = "BattleOptimization.";

        static BattleOptimizationMenu()
        {
            BattleOptimization.Recognition = Load(nameof(BattleOptimization.Recognition));
            BattleOptimization.MoraleWave = Load(nameof(BattleOptimization.MoraleWave));
            BattleOptimization.TickLimit = Load(nameof(BattleOptimization.TickLimit));
            BattleOptimization.DepthSorting = Load(nameof(BattleOptimization.DepthSorting));
            BattleOptimization.GpuTrail = Load(nameof(BattleOptimization.GpuTrail));
            BattleOptimization.ViewPrewarm = Load(nameof(BattleOptimization.ViewPrewarm));
        }

        [MenuItem(Root + "All New", priority = 0)]
        public static void UseNew() => SetAll(true);

        [MenuItem(Root + "All Old", priority = 1)]
        public static void UseOld() => SetAll(false);

        [MenuItem(RecognitionPath, priority = 20)]
        private static void ToggleRecognition() { BattleOptimization.Recognition = !BattleOptimization.Recognition; Save(); }

        [MenuItem(MoraleWavePath, priority = 21)]
        private static void ToggleMoraleWave() { BattleOptimization.MoraleWave = !BattleOptimization.MoraleWave; Save(); }

        [MenuItem(TickLimitPath, priority = 22)]
        private static void ToggleTickLimit() { BattleOptimization.TickLimit = !BattleOptimization.TickLimit; Save(); }

        [MenuItem(DepthSortingPath, priority = 23)]
        private static void ToggleDepthSorting() { BattleOptimization.DepthSorting = !BattleOptimization.DepthSorting; Save(); }

        [MenuItem(GpuTrailPath, priority = 24)]
        private static void ToggleGpuTrail() { BattleOptimization.GpuTrail = !BattleOptimization.GpuTrail; Save(); }

        [MenuItem(ViewPrewarmPath, priority = 25)]
        private static void ToggleViewPrewarm() { BattleOptimization.ViewPrewarm = !BattleOptimization.ViewPrewarm; Save(); }

        [MenuItem(RecognitionPath, true)]
        private static bool CheckRecognition() => Check(RecognitionPath, BattleOptimization.Recognition);

        [MenuItem(MoraleWavePath, true)]
        private static bool CheckMoraleWave() => Check(MoraleWavePath, BattleOptimization.MoraleWave);

        [MenuItem(TickLimitPath, true)]
        private static bool CheckTickLimit() => Check(TickLimitPath, BattleOptimization.TickLimit);

        [MenuItem(DepthSortingPath, true)]
        private static bool CheckDepthSorting() => Check(DepthSortingPath, BattleOptimization.DepthSorting);

        [MenuItem(GpuTrailPath, true)]
        private static bool CheckGpuTrail() => Check(GpuTrailPath, BattleOptimization.GpuTrail);

        [MenuItem(ViewPrewarmPath, true)]
        private static bool CheckViewPrewarm() => Check(ViewPrewarmPath, BattleOptimization.ViewPrewarm);

        private static bool Check(string path, bool isOn)
        {
            Menu.SetChecked(path, isOn);
            return true;
        }

        private static void SetAll(bool enabled)
        {
            BattleOptimization.SetAll(enabled);
            Save();
        }

        private static void Save()
        {
            SessionState.SetBool(KeyPrefix + nameof(BattleOptimization.Recognition), BattleOptimization.Recognition);
            SessionState.SetBool(KeyPrefix + nameof(BattleOptimization.MoraleWave), BattleOptimization.MoraleWave);
            SessionState.SetBool(KeyPrefix + nameof(BattleOptimization.TickLimit), BattleOptimization.TickLimit);
            SessionState.SetBool(KeyPrefix + nameof(BattleOptimization.DepthSorting), BattleOptimization.DepthSorting);
            SessionState.SetBool(KeyPrefix + nameof(BattleOptimization.GpuTrail), BattleOptimization.GpuTrail);
            SessionState.SetBool(KeyPrefix + nameof(BattleOptimization.ViewPrewarm), BattleOptimization.ViewPrewarm);
        }

        private static bool Load(string name) => SessionState.GetBool(KeyPrefix + name, true);
    }
}
