using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Cameras;
using Game.Gameplay.Run;
using Game.Gameplay.Vehicle;
using Game.Systems.Input;
using Game.Systems.Platform;
using UnityEngine;

namespace Game.Boot.Root
{
    /// <summary>Puts one run together on the test course, so the raft can be driven before the
    /// menus and levels exist. Replaced by the real boot and level loading.</summary>
    public sealed class RaftTestRun : MonoBehaviour
    {
        public RaftMotor raftPrefab;
        public RaftDefinition definition;
        public FollowCamera followCamera;

        public RaftMotor Motor { get; private set; }
        public DeviceControls Controls { get; private set; }

        RunEvents _events;

        void Awake()
        {
            Application.targetFrameRate = 60;
            var log = new EngineLogSink();
            // the testing values every Godot level uses, with a shorter countdown
            var rules = new RunRules { CountdownSeconds = 1, ThrustDrainPerSecond = 0 };
            _events = new RunEvents(log);
            var machine = new RunStateMachine(_events, log);
            var referee = new RunReferee(rules, new EnergyModel(rules), machine, _events,
                new RunId(System.Guid.NewGuid().ToByteArray()), "level.test", log);
            var ticker = gameObject.AddComponent<RunTicker>();
            Controls = gameObject.AddComponent<DeviceControls>();
            Motor = Instantiate(raftPrefab);
            Motor.Construct(definition, Vector3.zero, log, ticker);
            ticker.Construct(machine, referee, Motor, new IIntentSource[] { Controls.Collector });
            followCamera.Bind(Motor.transform);
            machine.TryMove(RunPhase.Countdown);
        }

        void OnDestroy() => _events?.Dispose();

        void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = Screen.height / 30 };
            GUI.Label(new Rect(Screen.height / 40, Screen.height / 40, Screen.width, Screen.height / 15),
                $"{Application.productName} {Application.version} - raft test", style);
        }
    }
}
