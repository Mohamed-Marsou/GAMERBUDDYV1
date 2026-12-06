using System.IO.Compression;

namespace GamerBuddy.Core;

/// <summary>One zip with the database (games, history, settings) and the covers.</summary>
public static class Backup
{
    private const string DbName = "gamerbuddy.db";
    private const string PendingName = "pending-restore.zip";

    public static void Create(Store store, string zipFile)
    {
        var temp = Path.Combine(Path.GetTempPath(), "gb-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            store.CopyTo(temp);
            if (File.Exists(zipFile)) File.Delete(zipFile);
            using var zip = ZipFile.Open(zipFile, ZipArchiveMode.Create);
            zip.CreateEntryFromFile(temp, DbName, CompressionLevel.Optimal);
            if (Directory.Exists(store.CoverFolder))
                foreach (var cover in Directory.EnumerateFiles(store.CoverFolder))
                    zip.CreateEntryFromFile(cover, "covers/" + Path.GetFileName(cover), CompressionLevel.NoCompression);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    /// <summary>True when the file looks like one of our backups.</summary>
    public static bool IsBackup(string zipFile)
    {
        try { using var zip = ZipFile.OpenRead(zipFile); return zip.GetEntry(DbName) != null; }
        catch (Exception e) when (e is InvalidDataException or IOException) { return false; }
    }

    /// <summary>The database is in use, so the restore is applied the next time the app starts.</summary>
    public static void Stage(string dataFolder, string zipFile) => File.Copy(zipFile, Path.Combine(dataFolder, PendingName), true);

    public static bool ApplyPending(string dataFolder)
    {
        var pending = Path.Combine(dataFolder, PendingName);
        if (!File.Exists(pending)) return false;
        try
        {
            using (var zip = ZipFile.OpenRead(pending))
            {
                var db = Path.Combine(dataFolder, DbName);
                foreach (var ext in new[] { "", "-wal", "-shm" }) if (File.Exists(db + ext)) File.Delete(db + ext);
                zip.GetEntry(DbName)!.ExtractToFile(db, true);
                var covers = Path.Combine(dataFolder, "covers");
                Directory.CreateDirectory(covers);
                foreach (var e in zip.Entries.Where(e => e.FullName.StartsWith("covers/", StringComparison.Ordinal) && e.Name.Length > 0))
                    e.ExtractToFile(Path.Combine(covers, Path.GetFileName(e.Name)), true);
            }
            File.Delete(pending);
            return true;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return false; }
    }
}
