using System;

namespace PlayerReady.GorillaLobby.Core
{
    /// <summary>Status states per SPEC §2 (serialized lowercase).</summary>
    public enum LobbyState
    {
        Disabled,
        Waiting,
        Joining,
        Joined,
        Failed,
    }

    /// <summary>
    /// Contents of gorilla-lobby.status.json (status schema v1, SPEC §2).
    /// The plugin writes it atomically; the ReadyFleet agent polls it.
    /// </summary>
    public sealed class LobbyStatus
    {
        public int V { get; set; } = 1;

        public LobbyState State { get; set; }

        /// <summary>Current/target room code, or null when there is none.</summary>
        public string Room { get; set; }

        public int Players { get; set; }

        /// <summary>Short reason, only ever set on the failed state.</summary>
        public string Error { get; set; }

        /// <summary>UTC.</summary>
        public DateTime Ts { get; set; }

        public string PluginVersion { get; set; }

        public string GameVersion { get; set; }
    }
}
