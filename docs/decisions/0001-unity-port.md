# 0001: port from Godot to Unity

- Date: 2026-12-14

## Decision
The game moves to Unity 6000.3.30f1 with URP. The Godot version at tag `godot-final` is the
specification: port what it does before adding anything.

Phases: setup, core rules, raft, levels, screens and flow, art and sound, tools and quality.
Online play, ads and purchases follow the port. The raft code takes a list of riders (one for now)
so that four players can be added later.
