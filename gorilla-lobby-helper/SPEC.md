# gorilla-lobby-helper — repo spec

> Drop this file into the new repo as `SPEC.md`. It is self-contained: the
> ReadyApp/ReadyFleet context lives in
> `readyapp:docs/plans/2026-06-12-gorilla-tag-lobby-helper-spec.md`.

**What this is:** a minimal BepInEx plugin for Gorilla Tag that joins a
private lobby code supplied by a local config file — written by the
ReadyFleet agent on each VR pod — so every pod at a venue lands in the same
lobby with no headset-side input. One plugin, one job.

**What this is not:** no gameplay modification, no cosmetics, no player UI,
no public matchmaking interaction. Join-by-code only — functionally
identical to typing the code on the in-game computer. Keep it that way; it
is the basis of the ToS posture.

---

## 1. Stack

| Piece | Choice | Notes |
|---|---|---|
| Game | Gorilla Tag (Steam, Mono/Unity) | not IL2CPP — plain BepInEx 5 |
| Loader | BepInEx 5.x | the standard GT loader |
| Lib | [Utilla](https://github.com/legoandmars/Utilla) | provides `RoomUtils.JoinPrivateLobby(code, casual)` + `GameInitialized` event |
| Project | C# class library, `netstandard2.0` | referencing BepInEx, Utilla, game DLLs |

⚠️ **Verify exact Utilla API names against the pinned release before coding**
(`Utilla.Utils.RoomUtils.JoinPrivateLobby(string)` /
`JoinPrivateLobby(string, bool casual)` and the `GameInitialized` event are
per its README; signatures move occasionally).

## 2. File contracts (the integration surface)

Both paths are owned by the ReadyFleet agent; the plugin only reads one and
writes the other. **These two schemas are the API — version them.**

### Config (read): `C:\ProgramData\PlayerReady\gorilla-lobby.json`

```json
{
  "v": 1,
  "enabled": true,
  "code": "PRPTS7K2Q",
  "casual": false,
  "updatedAt": "2026-06-13T10:58:02Z"
}
```

- `code`: uppercase alphanumeric, ≤10 chars (GT private-code rules). The
  plugin uppercases + strips whitespace defensively.
- `updatedAt` is the change trigger: re-join whenever it advances, even if
  `code` is unchanged (lets staff force a re-join).
- Missing/corrupt file or `enabled:false` → plugin does nothing (vanilla GT).

### Status (write): `C:\ProgramData\PlayerReady\gorilla-lobby.status.json`

```json
{
  "v": 1,
  "state": "joined",
  "room": "PRPTS7K2Q",
  "players": 4,
  "error": null,
  "ts": "2026-06-13T10:58:31Z",
  "pluginVersion": "1.0.0",
  "gameVersion": "<Application.version>"
}
```

- `state`: `disabled | waiting | joining | joined | failed`
- Write atomically (temp file + move) — the agent polls this file.
- `error`: short reason on `failed` (`photon_timeout`, `bad_code`,
  `room_full`, `exception:<type>`).

## 3. Behaviour

1. **Boot:** plugin loads → state `waiting`. On Utilla `GameInitialized`
   (and Photon connected — poll `PhotonNetwork.IsConnectedAndReady` if
   needed), read config. If enabled → `joining` → `JoinPrivateLobby(code,
   casual)`.
2. **Retries:** 3 attempts, 5s/10s/20s backoff (cold-boot Photon connects
   are slow). Exhausted → `failed` + reason. Never crash the game — every
   hook body is try/caught.
3. **Hot re-join:** `FileSystemWatcher` on the config path (debounce ~500ms;
   watch `Changed`+`Created`; re-read on event). If in a room and
   `updatedAt` advanced → leave room → join new code. This is what lets
   ReadyApp re-point pods mid-session.
4. **Room events:** on Utilla `RoomJoined`/`RoomLeft`, update status
   (`joined` + player count / back to `waiting`).
5. **Kill switch:** config `enabled:false` at any time → if the plugin
   joined the current room, do nothing further (don't yank players out);
   state `disabled`. A GT update that breaks the plugin must degrade to
   "staff type the code manually" — never to "game won't start".

## 4. Plugin skeleton

```csharp
[BepInPlugin("uk.co.player-ready.gorillalobby", "PlayerReady Gorilla Lobby", "1.0.0")]
[BepInDependency("org.legoandmars.gorillatag.utilla")]
public class GorillaLobbyPlugin : BaseUnityPlugin
{
    private const string ConfigPath = @"C:\ProgramData\PlayerReady\gorilla-lobby.json";
    private const string StatusPath = @"C:\ProgramData\PlayerReady\gorilla-lobby.status.json";

    private LobbyConfig _config;          // last parsed config
    private FileSystemWatcher _watcher;   // debounced, see §3.3
    private bool _gameReady;

    private void Awake()
    {
        Utilla.Events.GameInitialized += OnGameInitialized;  // verify name vs pinned Utilla
        StartWatcher();
        WriteStatus("waiting");
    }

    private void OnGameInitialized(object sender, EventArgs e)
    {
        _gameReady = true;
        TryJoin();   // reads config, honours enabled flag, retries via coroutine
    }

    private void OnConfigChanged()       // debounced watcher callback
    {
        var next = ReadConfig();
        if (next == null || !_gameReady) { _config = next; return; }
        if (next.Enabled && next.UpdatedAt > (_config?.UpdatedAt ?? DateTime.MinValue))
        {
            _config = next;
            StartCoroutine(LeaveThenJoin(next));  // PhotonNetwork.LeaveRoom → JoinPrivateLobby
        }
    }

    // TryJoin / LeaveThenJoin: coroutines with the §3.2 retry ladder, each
    // attempt: Utilla.Utils.RoomUtils.JoinPrivateLobby(cfg.Code, cfg.Casual);
    // RoomJoined/RoomLeft handlers update the status file.
    // WriteStatus: serialize → write temp → File.Move (atomic).
}
```

(Skeleton is illustrative — the real work is the retry/timing coroutines and
defensive parsing. Total expected size: ~250 lines.)

## 5. Repo layout

```
gorilla-lobby-helper/
  SPEC.md                  ← this file
  src/GorillaLobby/        ← csproj + plugin
  lib/                     ← gitignored: game/BepInEx/Utilla reference DLLs
  scripts/copy-refs.ps1    ← pulls reference DLLs from a local GT install
  .github/workflows/build.yml  ← dotnet build + artifact (DLL) on tag
  CHANGELOG.md             ← pin: GT version, Utilla version per release
```

- Reference DLLs (`Assembly-CSharp`, Photon, BepInEx, Utilla) are **never
  committed** — `copy-refs.ps1` copies them from a local install; CI can use
  a stripped-assemblies approach later if wanted.
- Release artifact = single `PlayerReady.GorillaLobby.dll`. Deployed to pods
  by the ReadyFleet agent (managed file → `BepInEx/plugins/`), like any
  other managed file.

## 6. Test plan

**Bench (no game):** unit-test config parsing (corrupt/missing/casing),
status serialization, debounce logic — keep these in plain classes so they
test without Unity.

**Pod 1 (manual, exit criteria for phase 1):**
1. Hand-write config with a code → boot GT → headset lands in that private
   lobby with no input. Status file shows `joined`.
2. Edit the code while in-game → pod leaves and re-joins the new code.
3. `enabled:false` → vanilla behaviour; bad code → `failed` +
   `bad_code`-class error; no config file → vanilla behaviour.
4. Crash-safety: corrupt JSON mid-game → plugin logs, stays in room, game
   unaffected.

**Two pods:** same config code on both → both in one lobby, `players: 2`.

## 7. Gates before venue rollout (carried from the parent spec)

1. **Another Axiom ToS check** — auto-join via Utilla, commercial venue,
   private lobbies, zero gameplay modification. Document the answer in this
   repo's README.
2. GT update cadence: after every game update, the 5-minute smoke test
   (boot one pod, auto-join works) before the weekend. Status file's
   `gameVersion`/`pluginVersion` lets ReadyApp flag drift proactively.

## 8. Out of scope (here)

The ReadyFleet `gt_lobby` command (config write + `startGame` + status
read-back) and the ReadyApp launcher UI (pod selector, code field, progress
list) are specced in `readyapp:docs/plans/2026-06-12-gorilla-tag-lobby-helper-spec.md`.
This repo's only contract with them is the two JSON files in §2.
