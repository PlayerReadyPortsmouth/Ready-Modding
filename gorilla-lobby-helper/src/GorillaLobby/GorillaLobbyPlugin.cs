using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Photon.Pun;
using Photon.Realtime;
using PlayerReady.GorillaLobby.Core;
using UnityEngine;

namespace PlayerReady.GorillaLobby
{
    /// <summary>
    /// Joins the private lobby code supplied by the ReadyFleet agent via
    /// C:\ProgramData\PlayerReady\gorilla-lobby.json and reports progress to
    /// gorilla-lobby.status.json. Join-by-code only — no gameplay modification
    /// (SPEC.md). Every hook body is try/caught: a broken plugin must degrade
    /// to vanilla GT, never to "game won't start" (SPEC §3.5).
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("org.legoandmars.gorillatag.utilla")]
    public class GorillaLobbyPlugin : BaseUnityPlugin, IMatchmakingCallbacks
    {
        public const string PluginGuid = "uk.co.player-ready.gorillalobby";
        public const string PluginName = "PlayerReady Gorilla Lobby";
        public const string PluginVersion = "1.0.0";

        private const string ConfigPath = @"C:\ProgramData\PlayerReady\gorilla-lobby.json";
        private const string StatusPath = @"C:\ProgramData\PlayerReady\gorilla-lobby.status.json";

        private static readonly TimeSpan DebounceQuiet = TimeSpan.FromMilliseconds(500);
        private const float PhotonReadyTimeoutSeconds = 90f;
        private const float LeaveRoomTimeoutSeconds = 10f;
        private const float PlayerCountRefreshSeconds = 5f;

        private readonly ChangeDebouncer _debouncer = new ChangeDebouncer(DebounceQuiet);

        private LobbyConfig _config;
        private FileSystemWatcher _watcher;
        private bool _gameReady;
        private Coroutine _joinRoutine;
        private LobbyState _state = LobbyState.Waiting;
        private string _targetCode;
        private string _joinFailReason;
        private int _lastWrittenPlayers;
        private float _playerRefreshTimer;

        private void Awake()
        {
            try
            {
                global::Utilla.Events.GameInitialized += OnGameInitialized;
                global::Utilla.Events.RoomJoined += OnRoomJoined;
                global::Utilla.Events.RoomLeft += OnRoomLeft;
                PhotonNetwork.AddCallbackTarget(this);

                _config = ReadConfigSafe();
                StartWatcher();
                WriteStatus(_config != null && _config.Enabled ? LobbyState.Waiting : LobbyState.Disabled);
            }
            catch (Exception ex)
            {
                Logger.LogError($"Awake failed, plugin inactive: {ex}");
            }
        }

        private void OnDestroy()
        {
            try
            {
                global::Utilla.Events.GameInitialized -= OnGameInitialized;
                global::Utilla.Events.RoomJoined -= OnRoomJoined;
                global::Utilla.Events.RoomLeft -= OnRoomLeft;
                PhotonNetwork.RemoveCallbackTarget(this);
                _watcher?.Dispose();
            }
            catch
            {
                // Shutdown — nothing useful to do.
            }
        }

        private void Update()
        {
            try
            {
                if (_debouncer.TryConsume(DateTime.UtcNow))
                {
                    OnConfigFileChanged();
                }

                RefreshPlayerCount();
            }
            catch (Exception ex)
            {
                Logger.LogError($"Update failed: {ex}");
            }
        }

        private void OnGameInitialized(object sender, EventArgs e)
        {
            try
            {
                _gameReady = true;
                if (_config != null && _config.Enabled)
                {
                    StartJoin(_config);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"GameInitialized handler failed: {ex}");
            }
        }

        // ---- config watching (SPEC §3.3) ------------------------------------

        private void StartWatcher()
        {
            try
            {
                var dir = Path.GetDirectoryName(ConfigPath);
                Directory.CreateDirectory(dir);

                _watcher = new FileSystemWatcher(dir, Path.GetFileName(ConfigPath))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                };
                _watcher.Changed += (s, e) => _debouncer.Poke(DateTime.UtcNow);
                _watcher.Created += (s, e) => _debouncer.Poke(DateTime.UtcNow);
                // The agent writes atomically (temp + move), which surfaces as a rename.
                _watcher.Renamed += (s, e) => _debouncer.Poke(DateTime.UtcNow);
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex)
            {
                // No watcher means no hot re-join, but the boot-time join still works.
                Logger.LogError($"Config watcher unavailable: {ex.Message}");
            }
        }

        private void OnConfigFileChanged()
        {
            var next = ReadConfigSafe();
            if (next == null)
            {
                // Corrupt/missing mid-game: log, keep current state, stay in room (SPEC §6.4).
                Logger.LogWarning("gorilla-lobby.json missing or unreadable; keeping current state.");
                return;
            }

            var prev = _config;
            _config = next;

            if (!next.Enabled)
            {
                // Kill switch: stop driving, but never yank players out (SPEC §3.5).
                CancelJoin();
                WriteStatus(LobbyState.Disabled);
                return;
            }

            if (!_gameReady)
            {
                WriteStatus(LobbyState.Waiting);
                return;
            }

            var shouldJoin = prev == null || !prev.Enabled || next.UpdatedAt > prev.UpdatedAt;
            if (shouldJoin)
            {
                StartJoin(next);
            }
        }

        private LobbyConfig ReadConfigSafe()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    return null;
                }

                return ConfigParser.Parse(File.ReadAllText(ConfigPath));
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"Could not read config: {ex.Message}");
                return null;
            }
        }

        // ---- joining (SPEC §3.1–3.2) -----------------------------------------

        private void StartJoin(LobbyConfig cfg)
        {
            CancelJoin();
            _joinRoutine = StartCoroutine(JoinRoutine(cfg));
        }

        private void CancelJoin()
        {
            if (_joinRoutine != null)
            {
                StopCoroutine(_joinRoutine);
                _joinRoutine = null;
            }
        }

        private IEnumerator JoinRoutine(LobbyConfig cfg)
        {
            var code = ConfigParser.NormalizeCode(cfg.Code);
            _targetCode = code;
            _joinFailReason = null;

            if (!ConfigParser.IsValidCode(code))
            {
                _joinRoutine = null;
                WriteStatus(LobbyState.Failed, "bad_code");
                yield break;
            }

            WriteStatus(LobbyState.Joining);

            // Leave the current room first — covers both a code change and a
            // forced re-join of the same code (updatedAt advanced, SPEC §3.3).
            if (SafePhoton(() => PhotonNetwork.InRoom))
            {
                try
                {
                    PhotonNetwork.LeaveRoom();
                }
                catch (Exception ex)
                {
                    Logger.LogError($"LeaveRoom failed: {ex.Message}");
                }

                for (var waited = 0f; SafePhoton(() => PhotonNetwork.InRoom) && waited < LeaveRoomTimeoutSeconds; waited += 0.25f)
                {
                    yield return new WaitForSeconds(0.25f);
                }
            }

            // Cold-boot Photon connects are slow; wait for the client to be ready
            // before burning retry attempts.
            for (var waited = 0f; !SafePhoton(() => PhotonNetwork.IsConnectedAndReady) && waited < PhotonReadyTimeoutSeconds; waited += 0.5f)
            {
                yield return new WaitForSeconds(0.5f);
            }

            foreach (var delay in RetryPolicy.JoinRetryDelaysSeconds)
            {
                AttemptJoin(code, cfg.Casual);

                for (var waited = 0f; waited < delay; waited += 0.25f)
                {
                    if (IsInTargetRoom(code))
                    {
                        // OnRoomJoined wrote the joined status.
                        _joinRoutine = null;
                        yield break;
                    }

                    yield return new WaitForSeconds(0.25f);
                }
            }

            _joinRoutine = null;
            WriteStatus(LobbyState.Failed, _joinFailReason ?? "photon_timeout");
        }

        private void AttemptJoin(string code, bool casual)
        {
            try
            {
                Logger.LogInfo($"Joining private lobby '{code}' (casual={casual})");
                global::Utilla.Utils.RoomUtils.JoinPrivateLobby(code, casual);
            }
            catch (Exception ex)
            {
                _joinFailReason = $"exception:{ex.GetType().Name}";
                Logger.LogError($"JoinPrivateLobby threw: {ex}");
            }
        }

        private bool IsInTargetRoom(string code)
        {
            return SafePhoton(() => PhotonNetwork.InRoom
                && string.Equals(PhotonNetwork.CurrentRoom?.Name, code, StringComparison.OrdinalIgnoreCase));
        }

        // ---- room events (SPEC §3.4) -----------------------------------------

        private void OnRoomJoined(object sender, global::Utilla.RoomJoinedArgs e)
        {
            try
            {
                WriteStatus(LobbyState.Joined);
            }
            catch (Exception ex)
            {
                Logger.LogError($"RoomJoined handler failed: {ex}");
            }
        }

        private void OnRoomLeft(object sender, global::Utilla.RoomJoinedArgs e)
        {
            try
            {
                // Mid re-join the routine writes 'joining' itself; and after the
                // kill switch we stay 'disabled' rather than flipping to waiting.
                if (_joinRoutine != null || _state == LobbyState.Disabled)
                {
                    return;
                }

                WriteStatus(LobbyState.Waiting);
            }
            catch (Exception ex)
            {
                Logger.LogError($"RoomLeft handler failed: {ex}");
            }
        }

        private void RefreshPlayerCount()
        {
            if (_state != LobbyState.Joined || !SafePhoton(() => PhotonNetwork.InRoom))
            {
                return;
            }

            _playerRefreshTimer += Time.unscaledDeltaTime;
            if (_playerRefreshTimer < PlayerCountRefreshSeconds)
            {
                return;
            }

            _playerRefreshTimer = 0f;
            if (CurrentPlayers() != _lastWrittenPlayers)
            {
                WriteStatus(LobbyState.Joined);
            }
        }

        // ---- Photon matchmaking callbacks (failure reasons, SPEC §2) ----------

        public void OnJoinRoomFailed(short returnCode, string message)
        {
            try
            {
                _joinFailReason = MapPhotonError(returnCode);
                Logger.LogWarning($"Photon join failed ({returnCode}): {message}");
            }
            catch
            {
            }
        }

        public void OnCreateRoomFailed(short returnCode, string message)
        {
            try
            {
                _joinFailReason = MapPhotonError(returnCode);
                Logger.LogWarning($"Photon room create failed ({returnCode}): {message}");
            }
            catch
            {
            }
        }

        public void OnFriendListUpdate(List<FriendInfo> friendList)
        {
        }

        public void OnCreatedRoom()
        {
        }

        public void OnJoinedRoom()
        {
        }

        public void OnJoinRandomFailed(short returnCode, string message)
        {
        }

        public void OnLeftRoom()
        {
        }

        private static string MapPhotonError(short returnCode)
        {
            switch (returnCode)
            {
                case ErrorCode.GameFull:
                    return "room_full";
                case ErrorCode.GameClosed:
                    return "room_closed";
                case ErrorCode.GameDoesNotExist:
                    return "bad_code";
                default:
                    return $"photon_error_{returnCode}";
            }
        }

        // ---- status file (SPEC §2) --------------------------------------------

        private void WriteStatus(LobbyState state, string error = null)
        {
            _state = state;

            string room = null;
            if (state == LobbyState.Joined)
            {
                room = SafePhoton(() => PhotonNetwork.CurrentRoom?.Name) ?? _targetCode;
            }
            else if (state == LobbyState.Joining || state == LobbyState.Failed)
            {
                room = _targetCode;
            }

            var players = CurrentPlayers();
            var status = new LobbyStatus
            {
                State = state,
                Room = room,
                Players = players,
                Error = error,
                Ts = DateTime.UtcNow,
                PluginVersion = PluginVersion,
                GameVersion = SafeGameVersion(),
            };

            try
            {
                AtomicFileWriter.Write(StatusPath, StatusSerializer.Serialize(status));
                _lastWrittenPlayers = players;
            }
            catch (Exception ex)
            {
                Logger.LogError($"Status write failed: {ex.Message}");
            }
        }

        private int CurrentPlayers()
        {
            return SafePhoton(() => PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.PlayerCount : 0);
        }

        private static string SafeGameVersion()
        {
            try
            {
                return Application.version;
            }
            catch
            {
                return "unknown";
            }
        }

        private static T SafePhoton<T>(Func<T> get)
        {
            try
            {
                return get();
            }
            catch
            {
                return default;
            }
        }
    }
}
