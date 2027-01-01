namespace EdgeProfileEditor.Core;

public sealed record BackupSnapshot(
    string TimestampFolder,
    string FullPath,
    DateTime CreatedUtc,
    IReadOnlyList<string> Files);

public sealed class FitBackupService
{
    private readonly string _backupRoot;

    public FitBackupService(string? backupRoot = null)
    {
        _backupRoot = string.IsNullOrWhiteSpace(backupRoot)
            ? Path.Combine(Directory.GetCurrentDirectory(), "backups")
            : backupRoot;
    }

    public string BackupRoot => _backupRoot;

    public BackupSnapshot BackupFile(string sourceFilePath, DateTime? timestampUtc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        if (!File.Exists(sourceFilePath))
        {
            throw new FileNotFoundException("Source FIT file not found.", sourceFilePath);
        }

        var snapshotDir = CreateSnapshotDirectory(timestampUtc);
        var fileName = Path.GetFileName(sourceFilePath);
        var destination = Path.Combine(snapshotDir, fileName);
        File.Copy(sourceFilePath, destination, overwrite: true);

        return new BackupSnapshot(
            TimestampFolder: Path.GetFileName(snapshotDir),
            FullPath: snapshotDir,
            CreatedUtc: timestampUtc ?? DateTime.UtcNow,
            Files: [fileName]);
    }

    public BackupSnapshot BackupAllProfiles(GarminDriveInfo drive, DateTime? timestampUtc = null)
    {
        ArgumentNullException.ThrowIfNull(drive);
        if (drive.Profiles.Count == 0)
        {
            throw new InvalidOperationException($"No .fit profiles found in '{drive.SportsPath}'.");
        }

        var snapshotDir = CreateSnapshotDirectory(timestampUtc);
        var copied = new List<string>(drive.Profiles.Count);

        foreach (var profile in drive.Profiles)
        {
            var destination = Path.Combine(snapshotDir, profile.FileName);
            File.Copy(profile.FullPath, destination, overwrite: true);
            copied.Add(profile.FileName);
        }

        return new BackupSnapshot(
            TimestampFolder: Path.GetFileName(snapshotDir),
            FullPath: snapshotDir,
            CreatedUtc: timestampUtc ?? DateTime.UtcNow,
            Files: copied);
    }

    public IReadOnlyList<BackupSnapshot> ListSnapshots()
    {
        if (!Directory.Exists(_backupRoot))
        {
            return [];
        }

        return Directory.GetDirectories(_backupRoot)
            .Select(dir => new DirectoryInfo(dir))
            .OrderByDescending(d => d.Name, StringComparer.Ordinal)
            .Select(d => new BackupSnapshot(
                TimestampFolder: d.Name,
                FullPath: d.FullName,
                CreatedUtc: d.CreationTimeUtc,
                Files: Directory.GetFiles(d.FullName, "*.fit", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileName)
                    .Where(n => n is not null)
                    .Cast<string>()
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList()))
            .ToList();
    }

    private string CreateSnapshotDirectory(DateTime? timestampUtc)
    {
        var stamp = (timestampUtc ?? DateTime.UtcNow).ToString("yyyyMMdd-HHmmss");
        var candidate = Path.Combine(_backupRoot, stamp);

        // Avoid collisions if two backups happen within the same second.
        var suffix = 1;
        while (Directory.Exists(candidate))
        {
            candidate = Path.Combine(_backupRoot, $"{stamp}-{suffix++}");
        }

        Directory.CreateDirectory(candidate);
        return candidate;
    }
}
