using Game.Core.Ports;
using System.Globalization;
using Game.Core.App;
using Game.Core.Run;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>How a run ended. The result is already applied; this grants and saves nothing.</summary>
    public sealed class ResultScreen : ScreenView
    {
        public override ScreenLayer Layer => ScreenLayer.Popups;
        public override BackBehaviour Back => BackBehaviour.Custom;
        public ShownResult Shown;

        readonly IPauseService _pause;
        readonly IAppCommands _commands;
        readonly Text _title, _line, _detail, _saved, _earned;
        readonly StarRow _stars;
        readonly GameObject _next;
        PauseHold _hold;

        public ResultScreen(UiContext context, IPauseService pause, IAppCommands commands) : base(context, "Result")
        {
            _pause = pause;
            _commands = commands;
            Ui.Fill(Root, "Dim", new Color(0f, 0f, 0f, 0.55f), true);
            var column = Ui.Column(SafeAreaFit.Under(Root), 1100f, 24f);
            _title = Ui.Label(column, "Title", 72);
            _line = Ui.Label(column, "Line", 44);
            var starsHolder = Ui.Node(column, "Stars");
            Ui.Size(starsHolder.gameObject, 0f, 96f);
            _stars = new StarRow(starsHolder, "Row", 88f);
            Ui.Pin(_stars.Root, new Vector2(0.5f, 0.5f), Vector2.zero, _stars.Root.sizeDelta);
            _earned = Ui.Label(column, "Earned", 44, new Color(1f, 0.85f, 0.35f));
            _detail = Ui.Label(column, "Detail", 40);
            _saved = Ui.Label(column, "Saved", 40, Ui.Warning);
            _saved.text = Text("result.not_saved");
            var size = new Vector2(480f, 130f);
            var next = Ui.Button(column, "result.next", 52, size, commands.Next);
            next.SetText(Text("result.next"));
            _next = next.gameObject;
            Ui.Button(column, "result.retry", 52, size, commands.Retry).SetText(Text("result.retry"));
            Ui.Button(column, "result.home", 52, size, commands.GoHome).SetText(Text("result.home"));
        }

        public override bool Enter()
        {
            if (Shown == null) return false;
            _hold = _pause.Acquire(PauseReason.Result);
            var result = Shown.Result;
            var won = result.Outcome == RunOutcome.Won;
            _title.text = Text(won ? "result.won" : "result.lost");
            _line.text = Text(won ? "result.won_line" : "result.lost_line");
            var culture = CultureInfo.InvariantCulture;
            var detail = $"{Text("result.seconds")} {result.Seconds.ToString("0.0", culture)}\n"
                + $"{Text("hud.hits")} {result.HitCount}";
            if (Shown.BestTimeMs >= 0)
                detail += $"\n{Text("result.best")} {(Shown.BestTimeMs / 1000.0).ToString("0.0", culture)}";
            _detail.text = detail;
            _stars.Root.gameObject.SetActive(won);
            _stars.Show(Shown.Stars);
            _earned.text = $"{Text("result.coins")} +{Shown.Coins}   ({Text("shop.coins")} {Shown.TotalCoins})";
            _saved.gameObject.SetActive(!Shown.Kept);
            _next.SetActive(Shown.OfferNext);
            return true;
        }

        public override void Exit()
        {
            _hold?.Dispose();
            _hold = null;
        }

        public override void HandleBack() => _commands.GoHome();
    }
}
