using System;
using PlayerReady.GorillaLobby.Core;
using Xunit;

namespace GorillaLobby.Core.Tests
{
    public class ConfigParserTests
    {
        private const string ValidJson = @"{
            ""v"": 1,
            ""enabled"": true,
            ""code"": ""PRPTS7K2Q"",
            ""casual"": false,
            ""updatedAt"": ""2026-06-13T10:58:02Z""
        }";

        [Fact]
        public void Parse_ValidConfig_ReturnsAllFields()
        {
            var cfg = ConfigParser.Parse(ValidJson);

            Assert.NotNull(cfg);
            Assert.Equal(1, cfg.V);
            Assert.True(cfg.Enabled);
            Assert.Equal("PRPTS7K2Q", cfg.Code);
            Assert.False(cfg.Casual);
            Assert.Equal(new DateTime(2026, 6, 13, 10, 58, 2, DateTimeKind.Utc), cfg.UpdatedAt);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not json at all")]
        [InlineData("{ \"v\": 1, \"enabled\": tru")]
        [InlineData("[1, 2, 3]")]
        public void Parse_CorruptOrEmpty_ReturnsNull(string json)
        {
            Assert.Null(ConfigParser.Parse(json));
        }

        [Fact]
        public void Parse_UnsupportedSchemaVersion_ReturnsNull()
        {
            Assert.Null(ConfigParser.Parse(@"{ ""v"": 2, ""enabled"": true, ""code"": ""ABC"" }"));
        }

        [Fact]
        public void Parse_MissingVersion_ReturnsNull()
        {
            Assert.Null(ConfigParser.Parse(@"{ ""enabled"": true, ""code"": ""ABC"" }"));
        }

        [Fact]
        public void Parse_MissingEnabled_ReturnsNull()
        {
            Assert.Null(ConfigParser.Parse(@"{ ""v"": 1, ""code"": ""ABC"" }"));
        }

        [Fact]
        public void Parse_EnabledWrongType_ReturnsNull()
        {
            Assert.Null(ConfigParser.Parse(@"{ ""v"": 1, ""enabled"": ""yes"", ""code"": ""ABC"" }"));
        }

        [Fact]
        public void Parse_NormalizesCodeCasingAndWhitespace()
        {
            var cfg = ConfigParser.Parse(@"{ ""v"": 1, ""enabled"": true, ""code"": "" prp ts7k2q "" }");

            Assert.Equal("PRPTS7K2Q", cfg.Code);
        }

        [Fact]
        public void Parse_MissingOptionalFields_UsesDefaults()
        {
            var cfg = ConfigParser.Parse(@"{ ""v"": 1, ""enabled"": false }");

            Assert.NotNull(cfg);
            Assert.False(cfg.Enabled);
            Assert.Equal(string.Empty, cfg.Code);
            Assert.False(cfg.Casual);
            Assert.Equal(DateTime.MinValue, cfg.UpdatedAt);
        }

        [Fact]
        public void Parse_GarbageUpdatedAt_FallsBackToMinValue()
        {
            var cfg = ConfigParser.Parse(@"{ ""v"": 1, ""enabled"": true, ""code"": ""ABC"", ""updatedAt"": ""soon"" }");

            Assert.Equal(DateTime.MinValue, cfg.UpdatedAt);
        }

        [Fact]
        public void Parse_OffsetTimestamp_NormalizedToUtc()
        {
            var cfg = ConfigParser.Parse(@"{ ""v"": 1, ""enabled"": true, ""code"": ""ABC"", ""updatedAt"": ""2026-06-13T11:58:02+01:00"" }");

            Assert.Equal(new DateTime(2026, 6, 13, 10, 58, 2, DateTimeKind.Utc), cfg.UpdatedAt);
        }

        [Theory]
        [InlineData(null, "")]
        [InlineData("", "")]
        [InlineData("abc123", "ABC123")]
        [InlineData("  A B\tC\n ", "ABC")]
        public void NormalizeCode_Cases(string raw, string expected)
        {
            Assert.Equal(expected, ConfigParser.NormalizeCode(raw));
        }

        [Theory]
        [InlineData("PRPTS7K2Q", true)]
        [InlineData("A", true)]
        [InlineData("ABCDEFGHIJ", true)]
        [InlineData("", false)]
        [InlineData("ABCDEFGHIJK", false)]
        [InlineData("ABC-123", false)]
        [InlineData("abc", false)]
        public void IsValidCode_Cases(string code, bool expected)
        {
            Assert.Equal(expected, ConfigParser.IsValidCode(code));
        }
    }
}
