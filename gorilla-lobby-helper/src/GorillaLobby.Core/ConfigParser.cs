using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace PlayerReady.GorillaLobby.Core
{
    /// <summary>
    /// Defensive parser for the gorilla-lobby.json contract (SPEC §2).
    /// Any structural problem — corrupt JSON, wrong types, unsupported schema
    /// version — yields null, which the plugin treats as "do nothing" (vanilla GT).
    /// </summary>
    public static class ConfigParser
    {
        public const int SchemaVersion = 1;

        /// <summary>GT private codes are uppercase alphanumeric, at most this long.</summary>
        public const int MaxCodeLength = 10;

        public static LobbyConfig Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                JObject obj;
                // DateParseHandling.None keeps updatedAt a plain string so we
                // control the (strictly UTC) timestamp parsing ourselves.
                using (var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None })
                {
                    obj = JObject.Load(reader);
                }

                if (!(obj["v"] is JValue v) || v.Type != JTokenType.Integer || (int)v != SchemaVersion)
                {
                    return null;
                }

                if (!(obj["enabled"] is JValue enabled) || enabled.Type != JTokenType.Boolean)
                {
                    return null;
                }

                return new LobbyConfig
                {
                    V = (int)v,
                    Enabled = (bool)enabled,
                    Code = NormalizeCode(obj["code"]?.Type == JTokenType.String ? (string)obj["code"] : null),
                    Casual = obj["casual"]?.Type == JTokenType.Boolean && (bool)obj["casual"],
                    UpdatedAt = ParseTimestamp(obj["updatedAt"]?.Type == JTokenType.String ? (string)obj["updatedAt"] : null),
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Uppercases and strips all whitespace. Null becomes the empty string.</summary>
        public static string NormalizeCode(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            return new string(raw.Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();
        }

        /// <summary>True if the (already normalized) code satisfies GT private-code rules.</summary>
        public static bool IsValidCode(string normalized)
        {
            return !string.IsNullOrEmpty(normalized)
                && normalized.Length <= MaxCodeLength
                && normalized.All(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'));
        }

        /// <summary>
        /// Parses an ISO-8601 timestamp to UTC. Unparseable input maps to
        /// DateTime.MinValue so a config without a usable updatedAt still joins
        /// once but never triggers a re-join.
        /// </summary>
        public static DateTime ParseTimestamp(string raw)
        {
            if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
            {
                return parsed.UtcDateTime;
            }

            return DateTime.MinValue;
        }
    }
}
