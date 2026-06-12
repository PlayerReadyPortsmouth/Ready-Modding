using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace PlayerReady.GorillaLobby.Core
{
    /// <summary>Serializes LobbyStatus to the exact wire shape in SPEC §2.</summary>
    public static class StatusSerializer
    {
        public static string Serialize(LobbyStatus status)
        {
            var obj = new JObject
            {
                ["v"] = status.V,
                ["state"] = StateName(status.State),
                ["room"] = status.Room != null ? (JToken)status.Room : JValue.CreateNull(),
                ["players"] = status.Players,
                ["error"] = status.Error != null ? (JToken)status.Error : JValue.CreateNull(),
                ["ts"] = status.Ts.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
                ["pluginVersion"] = status.PluginVersion,
                ["gameVersion"] = status.GameVersion,
            };

            return obj.ToString(Formatting.Indented);
        }

        public static string StateName(LobbyState state)
        {
            return state.ToString().ToLowerInvariant();
        }
    }
}
