using Game.Core.Run;
using Game.Gameplay.Cameras;
using Game.Gameplay.Content;
using Game.Gameplay.Run;
using Game.Systems.Input;
using Game.Systems.Platform;
using UnityEngine;

namespace Game.Boot.Root
{
    /// <summary>A plain level list and readout, so every level can be played before the real
    /// screens are ported. Replaced by them.</summary>
    public sealed class PlayHarness : MonoBehaviour
    {
        public FollowCamera followCamera;

        public RunScope Run { get; private set; }
        public DeviceControls Controls { get; private set; }
        public GameCatalogue Catalogue { get; private set; }

        readonly EngineLogSink _log = new EngineLogSink();
        LevelDefinition _level;
        RunResult _result;
        GUIStyle _text, _button;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Catalogue = Resources.Load<GameCatalogue>(GameCatalogue.Path);
            Controls = gameObject.AddComponent<DeviceControls>();
            Controls.enabled = false;
        }

        public bool Play(LevelDefinition level)
        {
            Leave();
            _level = level;
            Controls.enabled = true;
            Run = RunComposer.Compose(new RunRequest
            {
                Level = level,
                Intent = Controls.Collector,
                Camera = followCamera,
                Log = _log,
                OnFinished = result => _result = result,
            });
            Run?.Begin();
            Controls.enabled = Run != null;
            return Run != null;
        }

        public void Leave()
        {
            Run?.Dispose();
            Run = null;
            _result = null;
            Controls.enabled = false;
        }

        void OnDestroy() => Run?.Dispose();

        void OnGUI()
        {
            var unit = Screen.height / 720f;
            _text ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
            _button ??= new GUIStyle(GUI.skin.button);
            _text.fontSize = Mathf.RoundToInt(30f * unit);
            _button.fontSize = Mathf.RoundToInt(28f * unit);
            var middle = Screen.width / 2f;

            if (Run == null)
            {
                GUI.Label(new Rect(0f, 40f * unit, Screen.width, 60f * unit),
                    $"{Application.productName} {Application.version}", _text);
                for (var index = 0; index < Catalogue.levels.Count; index++)
                    if (GUI.Button(new Rect(middle - 200f * unit, (120f + index * 90f) * unit, 400f * unit, 75f * unit),
                        Catalogue.levels[index].displayName, _button))
                        Play(Catalogue.levels[index]);
                return;
            }

            var tries = Run.Referee.AttemptLimit > 0
                ? $"Tries {Mathf.Max(0, Run.Referee.AttemptLimit - Run.Referee.HitCount)}" : "";
            var line = $"Coins {Run.Referee.PickupCount}    {tries}    "
                + $"Checkpoint {Run.Referee.CheckpointIndex + 1}/{Run.Level.checkpoints.Count}";
            GUI.Label(new Rect(0f, 16f * unit, Screen.width, 50f * unit), line, _text);
            if (Run.Phase == RunPhase.Countdown)
                GUI.Label(new Rect(0f, 200f * unit, Screen.width, 60f * unit),
                    Mathf.CeilToInt((float)Run.Referee.CountdownLeftSeconds).ToString(), _text);

            if (GUI.Button(new Rect(Screen.width - 170f * unit, 14f * unit, 150f * unit, 60f * unit), "Levels", _button))
            {
                Leave();
                return;
            }
            if (_result == null) return;
            var said = _result.Outcome == RunOutcome.Won ? $"You made it!  {_result.Seconds:0.0} s" : "Wrecked!";
            GUI.Label(new Rect(0f, 220f * unit, Screen.width, 60f * unit), said, _text);
            if (GUI.Button(new Rect(middle - 150f * unit, 310f * unit, 300f * unit, 75f * unit), "Play again", _button))
                Play(_level);
        }
    }
}
