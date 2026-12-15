using Game.Core.Ports;

namespace Game.Core.App
{
    /// <summary>What a screen does, apart from how it looks: the part a test can drive with a fake
    /// view and fake ports.</summary>
    public interface IScreenPresenter
    {
        /// <summary>False when there is nothing to show.</summary>
        bool Enter();
        void Exit();
        void HandleBack();
    }

    public interface IPauseView
    {
        void ShowMenu();
        void ShowCount(int number);
    }

    /// <summary>The pause menu and the short count before the run goes on. It holds the pause from
    /// the moment it is entered until it leaves.</summary>
    public sealed class PausePresenter : IScreenPresenter
    {
        readonly IPauseService _pause;
        readonly IPauseView _view;
        readonly System.Action _close;
        readonly float _resumeSeconds;
        float _left;
        PauseHold _hold;

        public PausePresenter(IPauseService pause, IPauseView view, System.Action close, float resumeSeconds)
        {
            _pause = pause;
            _view = view;
            _close = close;
            _resumeSeconds = resumeSeconds;
        }

        public bool IsCounting => _left > 0f;

        public bool Enter()
        {
            _hold = _pause.Acquire(PauseReason.UserMenu);
            ShowMenu();
            return true;
        }

        public void Exit()
        {
            ShowMenu();
            _hold?.Dispose();
            _hold = null;
        }

        /// <summary>Back resumes, or stops the count and shows the menu again.</summary>
        public void HandleBack()
        {
            if (IsCounting) ShowMenu();
            else Resume();
        }

        /// <summary>Also stops a count in progress.</summary>
        public void ShowMenu()
        {
            _left = 0f;
            _view.ShowMenu();
        }

        public void Resume()
        {
            if (_resumeSeconds <= 0f)
            {
                _close();
                return;
            }
            _left = _resumeSeconds;
            _view.ShowCount(Ceil(_left));
        }

        public void Tick(float delta)
        {
            if (!IsCounting) return;
            // the first frame back after a stall must not swallow the count
            _left -= delta < 0.1f ? delta : 0.1f;
            if (_left > 0f) _view.ShowCount(Ceil(_left));
            else
            {
                _left = 0f;
                _close();
            }
        }

        static int Ceil(float seconds) => (int)System.Math.Ceiling(seconds);
    }

    /// <summary>The result screen: it holds the pause while it is up, and back goes home.</summary>
    public sealed class ResultPresenter : IScreenPresenter
    {
        readonly IPauseService _pause;
        readonly IAppCommands _commands;
        readonly System.Func<bool> _hasResult;
        PauseHold _hold;

        public ResultPresenter(IPauseService pause, IAppCommands commands, System.Func<bool> hasResult)
        {
            _pause = pause;
            _commands = commands;
            _hasResult = hasResult;
        }

        public bool Enter()
        {
            if (!_hasResult()) return false;
            _hold = _pause.Acquire(PauseReason.Result);
            return true;
        }

        public void Exit()
        {
            _hold?.Dispose();
            _hold = null;
        }

        public void HandleBack() => _commands.GoHome();
    }
}
