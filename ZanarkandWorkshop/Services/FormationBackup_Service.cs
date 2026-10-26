using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FFXProjectEditor.Services;

/// <summary>Save-time history, separate from clean-original Recovery data.</summary>
public static class FormationBackup_Service
{
    public const int MaximumBackups = 20;
    private static readonly object Sync = new();
    public static string RootPath => Path.Combine(AppContext.BaseDirectory, "Backups", "Battle Formations");

    // An explicit root lets smoke tests use disposable fixtures without touching user history.
    public static string? Replace(string temporary, string target, string masterPath, string? backupRoot = null)
    {
        lock (Sync)
        {
            target = Path.GetFullPath(target);
            masterPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(masterPath));
            string relative = Path.GetRelativePath(masterPath, target);
            if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar))
                throw new IOException("The backup target is outside the destination project.");
            byte[] replacement = File.ReadAllBytes(temporary);
            if (!File.Exists(target))
            {
                File.Move(temporary, target);
                return null;
            }
            byte[] previous = File.ReadAllBytes(target);
            if (previous.SequenceEqual(replacement))
            {
                File.Delete(temporary);
                return null;
            }

            string history = Path.Combine(backupRoot ?? RootPath, Key(masterPath), Key(relative));
            string entry = Path.Combine(history, DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffffZ") + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(entry);
            string backup = Path.Combine(entry, Path.GetFileName(target));
            try
            {
                File.WriteAllBytes(backup, previous);
                string checksum = Convert.ToHexString(SHA256.HashData(previous));
                if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(backup))) != checksum)
                    throw new IOException("Backup verification failed. The project file has not been saved.");
                File.WriteAllText(Path.Combine(entry, "backup-info.json"), JsonSerializer.Serialize(new
                {
                    SchemaVersion = 1, ProjectPath = masterPath, RelativePath = relative,
                    CreatedUtc = DateTime.UtcNow, Sha256 = checksum, Length = previous.Length
                }, new JsonSerializerOptions { WriteIndented = true }));
                if (!File.ReadAllBytes(target).SequenceEqual(previous))
                    throw new IOException("The battle file changed while its backup was being created. Reopen it before saving.");
                File.Replace(temporary, target, null);
            }
            catch
            {
                // Only this newly created entry belongs to the failed save.
                try { Directory.Delete(entry, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                throw;
            }

            // Retention runs only after the verified backup and project save both succeeded.
            try
            {
                foreach (string old in Directory.GetDirectories(history)
                    .Where(path => IsEntryName(Path.GetFileName(path)))
                    .OrderByDescending(path => Path.GetFileName(path), StringComparer.Ordinal)
                    .Skip(MaximumBackups))
                    Directory.Delete(old, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return "Saved, but older backups could not be removed: " + ex.Message;
            }
            return null;
        }
    }

    private static string Key(string path) => Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())))[..32];

    private static bool IsEntryName(string name) => name.Length == 56 && name[23] == '-' &&
        DateTime.TryParseExact(name[..23], "yyyyMMddTHHmmssfffffffZ", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out _) && Guid.TryParseExact(name[24..], "N", out _);
}
