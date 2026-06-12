# Changelog

Every release pins the Gorilla Tag and Utilla versions it was built and
smoke-tested against (SPEC §7).

## Unreleased

- Initial plugin: auto-join a private lobby code from
  `C:\ProgramData\PlayerReady\gorilla-lobby.json` (config schema v1), status
  reporting to `gorilla-lobby.status.json` (status schema v1, atomic writes).
- Hot re-join on `updatedAt` advance via debounced `FileSystemWatcher`.
- Retry ladder 5s/10s/20s; failure reasons `bad_code`, `room_full`,
  `room_closed`, `photon_timeout`, `exception:<type>`.
- Kill switch: `enabled:false` stops driving without pulling players out of
  the current room.

### Pins

| Component   | Version |
|-------------|---------|
| Gorilla Tag | _TBD — record `gameVersion` from the status file on the first pod smoke test_ |
| Utilla      | 1.6.14 |
| BepInEx     | 5.x |
