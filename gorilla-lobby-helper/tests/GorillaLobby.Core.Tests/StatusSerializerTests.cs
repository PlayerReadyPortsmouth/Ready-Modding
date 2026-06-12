using System;
using Newtonsoft.Json.Linq;
using PlayerReady.GorillaLobby.Core;
using Xunit;

namespace GorillaLobby.Core.Tests
{
    public class StatusSerializerTests
    {
        private static LobbyStatus JoinedStatus()
        {
            return new LobbyStatus
            {
                State = LobbyState.Joined,
                Room = "PRPTS7K2Q",
                Players = 4,
                Error = null,
                Ts = new DateTime(2026, 6, 13, 10, 58, 31, DateTimeKind.Utc),
                PluginVersion = "1.0.0",
                GameVersion = "1.2.3",
            };
        }

        [Fact]
        public void Serialize_JoinedStatus_MatchesSpecShape()
        {
            var json = JObject.Parse(StatusSerializer.Serialize(JoinedStatus()));

            Assert.Equal(1, (int)json["v"]);
            Assert.Equal("joined", (string)json["state"]);
            Assert.Equal("PRPTS7K2Q", (string)json["room"]);
            Assert.Equal(4, (int)json["players"]);
            Assert.Equal(JTokenType.Null, json["error"].Type);
            Assert.Equal("1.0.0", (string)json["pluginVersion"]);
            Assert.Equal("1.2.3", (string)json["gameVersion"]);
        }

        [Fact]
        public void Serialize_Timestamp_IsIso8601Utc()
        {
            // Raw string check: JObject would re-parse the date and hide formatting bugs.
            var raw = StatusSerializer.Serialize(JoinedStatus());

            Assert.Contains("\"ts\": \"2026-06-13T10:58:31Z\"", raw);
        }

        [Fact]
        public void Serialize_FailedStatus_CarriesError()
        {
            var status = new LobbyStatus
            {
                State = LobbyState.Failed,
                Room = "BADCODE",
                Error = "photon_timeout",
                Ts = DateTime.UtcNow,
                PluginVersion = "1.0.0",
                GameVersion = "1.2.3",
            };

            var json = JObject.Parse(StatusSerializer.Serialize(status));

            Assert.Equal("failed", (string)json["state"]);
            Assert.Equal("photon_timeout", (string)json["error"]);
        }

        [Fact]
        public void Serialize_NullRoom_IsJsonNull()
        {
            var status = new LobbyStatus
            {
                State = LobbyState.Waiting,
                Room = null,
                Ts = DateTime.UtcNow,
                PluginVersion = "1.0.0",
                GameVersion = "1.2.3",
            };

            var json = JObject.Parse(StatusSerializer.Serialize(status));

            Assert.Equal(JTokenType.Null, json["room"].Type);
        }

        [Theory]
        [InlineData(LobbyState.Disabled, "disabled")]
        [InlineData(LobbyState.Waiting, "waiting")]
        [InlineData(LobbyState.Joining, "joining")]
        [InlineData(LobbyState.Joined, "joined")]
        [InlineData(LobbyState.Failed, "failed")]
        public void StateName_AllStatesLowercase(LobbyState state, string expected)
        {
            Assert.Equal(expected, StatusSerializer.StateName(state));
        }
    }
}
