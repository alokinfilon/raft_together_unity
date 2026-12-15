using Game.Core.Ports;
using Game.Core.App;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>The pause menu and the short count before the run goes on. It holds the pause from
    /// the moment it is up until it leaves.</summary>
    public sealed class PauseScreen : ScreenView
    {
        public override ScreenLayer Layer => ScreenLayer.Popups;
        public override BackBehaviour Back => BackBehaviour.Custom;
        public bool IsCounting => _left > 0f;

        readonly IPauseService _pause;
        readonly float _resumeSeconds;
        readonly GameObject _title;
        readonly GameObject[] _buttons;
        readonly Text _count;
        float _left;
        PauseHold _hold;

        public PauseScreen(UiContext context, IPauseService pause, IAppCommands commands, float resumeSeconds)
            : base(context, "Pause")
        {
            _pause = pause;
            _resumeSeconds = resumeSeconds;
            Ui.Fill(Root, "Dim", new Color(0f, 0f, 0f, 0.55f), true);
            var column = Ui.Column(SafeAreaFit.Under(Root), 700f, 28f);
            var title = Ui.Label(column, "Title", 64);
            title.text = Text("pause.title");
            _title = title.gameObject;
            var size = new Vector2(480f, 130f);
            var resume = Ui.Button(column, "pause.resume", 52, size, Resume);
            resume.SetText(Text("pause.resume"));
            var retry = Ui.Button(column, "pause.retry", 52, size, commands.Retry);
            retry.SetText(Text("pause.retry"));
            // a run left this way records nothing, so it is asked once
            var home = Ui.Button(column, "pause.home", 52, size,
                () => context.Prompts.Confirm("confirm.leave_run", commands.GoHome));
            home.SetText(Text("pause.home"));
            _buttons = new[] { resume.gameObject, retry.gameObject, home.gameObject };
            _count = Ui.Label(column, "Count", 160);
            Root.gameObject.AddComponent<EveryFrame>().Ticked = Tick;
        }

        public override bool Enter()
        {
            _hold = _pause.Acquire(PauseReason.UserMenu);
            ShowButtons();
            return true;
        }

        public override void Exit()
        {
            ShowButtons();
            _hold?.Dispose();
            _hold = null;
        }

        /// <summary>Back resumes, or stops the count and shows the buttons again.</summary>
        public override void HandleBack()
        {
            if (IsCounting) ShowButtons();
            else Resume();
        }

        /// <summary>Also stops a count in progress.</summary>
        public void ShowButtons()
        {
            _left = 0f;
            _title.SetActive(true);
            foreach (var button in _buttons) button.SetActive(true);
            _count.gameObject.SetActive(false);
        }

        void Resume()
        {
            if (_resumeSeconds <= 0f)
            {
                Context.Router.Remove(ScreenId.Pause);
                return;
            }
            _left = _resumeSeconds;
            _title.SetActive(false);
            foreach (var button in _buttons) button.SetActive(false);
            _count.gameObject.SetActive(true);
            _count.text = Mathf.CeilToInt(_left).ToString();
        }

        void Tick(float delta)
        {
            if (!IsCounting) return;
            // the first frame back after a stall must not swallow the count
            _left -= Mathf.Min(delta, 0.1f);
            if (_left > 0f) _count.text = Mathf.CeilToInt(_left).ToString();
            else Context.Router.Remove(ScreenId.Pause);
        }
    }
}
