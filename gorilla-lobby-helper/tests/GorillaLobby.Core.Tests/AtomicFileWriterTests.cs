using System;
using System.IO;
using PlayerReady.GorillaLobby.Core;
using Xunit;

namespace GorillaLobby.Core.Tests
{
    public class AtomicFileWriterTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "gorilla-lobby-tests-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        [Fact]
        public void Write_NewFile_CreatesFileAndDirectory()
        {
            var path = Path.Combine(_dir, "nested", "status.json");

            AtomicFileWriter.Write(path, "hello");

            Assert.Equal("hello", File.ReadAllText(path));
        }

        [Fact]
        public void Write_ExistingFile_Overwrites()
        {
            var path = Path.Combine(_dir, "status.json");
            AtomicFileWriter.Write(path, "first");

            AtomicFileWriter.Write(path, "second");

            Assert.Equal("second", File.ReadAllText(path));
        }

        [Fact]
        public void Write_LeavesNoTempFileBehind()
        {
            var path = Path.Combine(_dir, "status.json");

            AtomicFileWriter.Write(path, "first");
            AtomicFileWriter.Write(path, "second");

            Assert.Equal(new[] { path }, Directory.GetFiles(_dir));
        }

        [Fact]
        public void Write_NoByteOrderMark()
        {
            var path = Path.Combine(_dir, "status.json");

            AtomicFileWriter.Write(path, "{}");

            Assert.Equal(new byte[] { (byte)'{', (byte)'}' }, File.ReadAllBytes(path));
        }
    }
}
