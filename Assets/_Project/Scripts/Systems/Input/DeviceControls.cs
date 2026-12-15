using System;
using Game.Core.Common;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Systems.Input
{
    /// <summary>Holds the collector and feeds it from the actions asset: the Run map for riding and
    /// the UI map for Cancel, which is also the Android back gesture. Fingers reach the collector
    /// through the on-screen controls of the HUD. Nothing else in the game reads a device.</summary>
    public sealed class DeviceControls : MonoBehaviour
    {
        public const string RunMap = "Run";
        public const string UiMap = "UI";
        const string KeysOrigin = "keys";

        public IntentCollector Collector { get; } = new IntentCollector();
        /// <summary>The Cancel action fired: Escape, the back gesture or a pad's back button.</summary>
        public event Action Cancelled;

        InputActionAsset _asset;
        InputAction _steer, _thrust, _action, _cancel;
        bool _runOn = true;
        /// <summary>Set by a reset: a key still held is ignored until it is let go and pressed again.</summary>
        bool _mustLetGo;

        /// <summary>Takes the actions asset. Without one no device reaches the game, which is logged.</summary>
        public void Use(InputActionAsset asset, ILog log)
        {
            Release();
            if (asset == null)
            {
                log?.Failure(LogCategory.Input, "actions", "no actions asset, so keys, pads and the back gesture are unavailable");
                return;
            }
            // a copy, so a test or a rebind cannot change the asset on disk
            _asset = Instantiate(asset);
            var run = _asset.FindActionMap(RunMap, true);
            _steer = run.FindAction("Steer", true);
            _thrust = run.FindAction("Thrust", true);
            _action = run.FindAction("Action", true);
            _cancel = _asset.FindActionMap(UiMap, true).FindAction("Cancel", true);
            _thrust.started += OnThrustStarted;
            _thrust.canceled += OnThrustEnded;
            _action.performed += OnAction;
            _cancel.performed += OnCancel;
            _asset.FindActionMap(UiMap, true).Enable();
            SetRunEnabled(_runOn);
        }

        /// <summary>A modal screen turns the Run map off; closing it turns it on, and a key still held
        /// has to be pressed again.</summary>
        public void SetRunEnabled(bool enabled)
        {
            _runOn = enabled;
            ReleaseAll();
            if (_asset == null) return;
            var run = _asset.FindActionMap(RunMap, true);
            if (enabled) run.Enable(); else run.Disable();
        }

        /// <summary>Lets go of everything held, and ignores keys still down until they are pressed again.</summary>
        public void ReleaseAll()
        {
            Collector.Reset();
            _mustLetGo = true;
        }

        void Update()
        {
            if (_steer == null || !_runOn) return;
            var value = _steer.ReadValue<float>();
            if (_mustLetGo)
            {
                if (value != 0f) return;
                _mustLetGo = false;
            }
            Collector.Steer(KeysOrigin, value);
        }

        void OnThrustStarted(InputAction.CallbackContext _) => Collector.Thrust(KeysOrigin, true);
        void OnThrustEnded(InputAction.CallbackContext _) => Collector.Thrust(KeysOrigin, false);
        void OnAction(InputAction.CallbackContext _) => Collector.PressAction();
        void OnCancel(InputAction.CallbackContext _) => Cancelled?.Invoke();

        void Release()
        {
            if (_asset == null) return;
            _thrust.started -= OnThrustStarted;
            _thrust.canceled -= OnThrustEnded;
            _action.performed -= OnAction;
            _cancel.performed -= OnCancel;
            _asset.Disable();
            Destroy(_asset);
            _asset = null;
        }

        void OnDestroy() => Release();
    }
}
