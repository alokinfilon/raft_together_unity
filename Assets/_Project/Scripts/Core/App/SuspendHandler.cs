using Game.Core.Ports;
using System;
using Game.Core.Common;

namespace Game.Core.App
{
    /// <summary>What happens when the app leaves and returns. Synchronous: the process may die at
    /// once.</summary>
    public sealed class SuspendHandler
    {
        readonly IPauseService _pause;
        readonly Func<bool> _isInRun;
        readonly Action _openPauseMenu, _releaseInput, _save;
        PauseHold _background, _interrupt;

        public SuspendHandler(IPauseService pause, Func<bool> isInRun, Action openPauseMenu,
            Action releaseInput, Action save)
        {
            _pause = pause;
            _isInRun = isInRun;
            _openPauseMenu = openPauseMenu;
            _releaseInput = releaseInput;
            _save = save;
        }

        public void Handle(LifecycleState state)
        {
            switch (state)
            {
                case LifecycleState.Background:
                    if (_background == null) _background = _pause.Acquire(PauseReason.AppBackground);
                    _releaseInput();
                    _save();
                    break;
                case LifecycleState.Interrupted:
                    if (_interrupt == null) _interrupt = _pause.Acquire(PauseReason.SystemInterrupt);
                    _releaseInput();
                    break;
                case LifecycleState.Foreground:
                    // the menu takes its hold before ours go, so no unpaused frame can happen
                    if (_isInRun()) _openPauseMenu();
                    _background?.Dispose();
                    _background = null;
                    _interrupt?.Dispose();
                    _interrupt = null;
                    break;
            }
        }
    }
}
