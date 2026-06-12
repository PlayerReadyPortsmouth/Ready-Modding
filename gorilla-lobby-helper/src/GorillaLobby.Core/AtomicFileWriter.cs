using System.IO;
using System.Text;

namespace PlayerReady.GorillaLobby.Core
{
    /// <summary>
    /// Atomic-ish file writes (temp file + move/replace, SPEC §2) so the
    /// polling agent never observes a half-written status file.
    /// </summary>
    public static class AtomicFileWriter
    {
        public static void Write(string path, string contents)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tmp = path + ".tmp";
            File.WriteAllText(tmp, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmp, path, destinationBackupFileName: null);
                }
                catch (IOException)
                {
                    // File.Replace can fail on non-NTFS volumes; fall back to
                    // delete+move, accepting the tiny missing-file window.
                    File.Delete(path);
                    File.Move(tmp, path);
                }
            }
            else
            {
                File.Move(tmp, path);
            }
        }
    }
}
