namespace Game.Core
{
    /// <summary>이동 게이지 강조 화면(설계 145 §5.1) - Field 이동 게이지가 구현한다.</summary>
    public interface IGaugePulseView
    {
        void Pulse();
    }

    public interface IGaugePulseBinder
    {
        void Bind(IGaugePulseView view);
        void Unbind(IGaugePulseView view);
    }

    /// <summary>
    /// 대본 명령 `gauge_pulse`(설계 145 §5.1, 기획 144 §12.5) - 이동 게이지 바에 펄스 강조. 무대 연출 명령은 대상이 대사 무대라 맞지 않아 따로 뒀다.
    /// 게이지는 Field 씬에만 있어 씬이 연결·해제하고, 연결된 화면이 없으면(Hub 등) 아무 일도 하지 않는다.
    /// </summary>
    public sealed class GaugePulseRouter : IGaugePulseBinder
    {
        public const string CommandName = "gauge_pulse";

        private IGaugePulseView view;

        public void Bind(IGaugePulseView newView) => view = newView;

        public void Unbind(IGaugePulseView leaving)
        {
            if (view == leaving) view = null;
        }

        public void Register(IDialogueCommandRegistry registry) => registry.AddCommand(CommandName, (System.Action)Pulse);

        public void Pulse() => view?.Pulse();
    }
}
