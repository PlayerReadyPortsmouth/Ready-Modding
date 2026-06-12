# gorilla-lobby-helper

A minimal BepInEx plugin for Gorilla Tag that joins a private lobby code
supplied by a local config file — written by the ReadyFleet agent on each VR
pod — so every pod at a venue lands in the same lobby with no headset-side
input. One plugin, one job. See [SPEC.md](SPEC.md) for the full contract.

**What this is not:** no gameplay modification, no cosmetics, no player UI, no
public matchmaking interaction. Join-by-code only — functionally identical to
typing the code on the in-game computer.

## ToS posture (SPEC §7 gate — incomplete)

> **TODO before any venue rollout:** get a fresh Another Axiom ToS answer for
> auto-join via Utilla at a commercial venue (private lobbies, zero gameplay
> modification) and document it here.

## How it works

1. On boot the plugin writes `state: waiting` to
   `C:\ProgramData\PlayerReady\gorilla-lobby.status.json`.
2. Once Utilla reports the game initialized (and Photon is connected), it
   reads `C:\ProgramData\PlayerReady\gorilla-lobby.json`; if `enabled`, it
   calls Utilla's `RoomUtils.JoinPrivateLobby(code, casual)` with a
   5s/10s/20s retry ladder.
3. A debounced `FileSystemWatcher` re-reads the config on change: if
   `updatedAt` advanced, the plugin leaves the current room and joins the new
   code (hot re-point mid-session).
4. `enabled: false` is the kill switch — the plugin stops driving but never
   pulls players out of a room they're already in.
5. Missing/corrupt config, or any internal failure, degrades to vanilla
   Gorilla Tag. Worst case is "staff type the code manually", never "game
   won't start".

The two JSON files are the entire integration surface with ReadyFleet/ReadyApp
— both schemas are versioned (`"v": 1`) and specified in [SPEC.md §2](SPEC.md).

## Building

The plugin references game DLLs that are never committed. On a machine with
Gorilla Tag + BepInEx 5 + [Utilla](https://github.com/legoandmars/Utilla)
(pinned: **1.6.14**) installed:

```powershell
.\scripts\copy-refs.ps1            # populate lib/ from the GT install
dotnet build src\GorillaLobby -c Release
```

Artifact: `src/GorillaLobby/bin/Release/netstandard2.0/PlayerReady.GorillaLobby.dll`
— a single DLL (the Core sources are compiled in). The ReadyFleet agent deploys
it to pods as a managed file into `BepInEx/plugins/`.

The bench tests (config parsing, status serialization, debounce — no Unity
needed) run anywhere and on CI:

```bash
dotnet test tests/GorillaLobby.Core.Tests
```

## Layout

```
SPEC.md                       the contract — read this first
src/GorillaLobby/             BepInEx plugin (builds the release DLL)
src/GorillaLobby.Core/        plain testable logic, compiled into the plugin
tests/GorillaLobby.Core.Tests bench tests (xunit, runs on CI)
lib/                          gitignored reference DLLs (copy-refs.ps1)
scripts/copy-refs.ps1         pulls reference DLLs from a local GT install
```

## After every Gorilla Tag update

Run the 5-minute smoke test before the weekend (SPEC §7): boot one pod,
confirm auto-join works, and check `gameVersion`/`pluginVersion` in the status
file. Record the pins in [CHANGELOG.md](CHANGELOG.md).

## Manual test plan

The pod-level exit criteria for phase 1 are in [SPEC.md §6](SPEC.md) — config
hand-written on a pod, code edit mid-game, kill switch, corrupt JSON
crash-safety, and the two-pod `players: 2` check.
