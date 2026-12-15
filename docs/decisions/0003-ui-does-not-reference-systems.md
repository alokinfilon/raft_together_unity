# 0003: the UI reaches input through a port

- Date: 2026-12-15
- Status: done. Master Architecture 04 (assembly table and rules), 02 (public surface).

## Context
`Game.UI` referenced `Game.Systems` because the HUD and the steering pad called `IntentCollector`
directly. The architecture says UI never references Systems: if code needs something from there, a
port is introduced. The layer test also allowed the reference, so it could not have caught it.

## Decision
- `Game.Core.Ports.IControlSink` (`Steer`, `Thrust`, `PressAction`) is what on-screen controls
  may tell the game. `IntentCollector` implements it as well as `IIntentSource`.
- `Hud` and `SteerPad` take an `IControlSink`. `AppRoot` passes the collector.
- `Game.UI.asmdef` no longer lists `Game.Systems`. `ProjectTests.TheLayersHold` now allows UI
  only Core and Gameplay.

## Consequence
Any other UI use of a Systems type fails to compile. A second control scheme (a gamepad, a remote
player) needs only another `IControlSink` and no UI change.
