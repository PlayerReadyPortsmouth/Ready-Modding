using System;

namespace PlayerReady.GorillaLobby.Core
{
    /// <summary>
    /// Parsed contents of gorilla-lobby.json (config schema v1, SPEC §2).
    /// Written by the ReadyFleet agent; the plugin only ever reads it.
    /// </summary>
    public sealed class LobbyConfig
    {
        public int V { get; set; }

        public bool Enabled { get; set; }

        /// <summary>Private lobby code, already normalized (uppercased, whitespace stripped).</summary>
        public string Code { get; set; }

        public bool Casual { get; set; }

        /// <summary>UTC. The change trigger: re-join whenever this advances, even if Code is unchanged.</summary>
        public DateTime UpdatedAt { get; set; }
    }
}
