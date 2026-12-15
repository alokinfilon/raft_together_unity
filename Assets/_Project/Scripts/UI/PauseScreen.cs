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
        public bool IsCounting => _presenter.IsCounting;

        readonly PausePresenter _presenter;
        readonly GameObject _title;
        readonly GameObject[] _buttons;
        readonly Text _count;

        public PauseScreen(UiContext context, IPauseService pause, IAppCommands commands, float resumeSeconds)
            : base(context, "Pause")
        {
            _presenter = new PausePresenter(pause, new View(this), () => context.Router.Remove(ScreenId.Pause), resumeSeconds);
            Ui.Fill(Root, "Dim", new Color(0f, 0f, 0f, 0.55f), true);
            var column = Ui.Column(SafeAreaFit.Under(Root), 700f, 28f);
            var title = Ui.Label(column, "Title", 64);
            title.text = Text("pause.title");
            _title = title.gameObject;
            var size = new Vector2(480f, 130f);
            var resume = Ui.Button(column, "pause.resume", 52, size, _presenter.Resume);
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

        public override bool Enter() => _presenter.Enter();
        public override void Exit() => _presenter.Exit();
        public override void HandleBack() => _presenter.HandleBack();

        /// <summary>Also stops a count in progress.</summary>
        public void ShowButtons() => _presenter.ShowMenu();

        void Tick(float delta) => _presenter.Tick(delta);

        sealed class View : IPauseView
        {
            readonly PauseScreen _screen;
            public View(PauseScreen screen) { _screen = screen; }

            public void ShowMenu()
            {
                _screen._title.SetActive(true);
                foreach (var button in _screen._buttons) button.SetActive(true);
                _screen._count.gameObject.SetActive(false);
            }

            public void ShowCount(int number)
            {
                _screen._title.SetActive(false);
                foreach (var button in _screen._buttons) button.SetActive(false);
                _screen._count.gameObject.SetActive(true);
                _screen._count.text = number.ToString();
            }
        }
    }
}
