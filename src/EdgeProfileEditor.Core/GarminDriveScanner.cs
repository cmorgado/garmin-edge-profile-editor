namespace EdgeProfileEditor.Core;

public sealed record GarminDriveInfo(
    string RootPath,
    string Label,
    string SportsPath,
    string NewFilesPath,
    IReadOnlyList<GarminProfileFile> Profiles);

public sealed record GarminProfileFile(
    string FileName,
    string FullPath,
    long ByteLength,
    DateTime LastWriteTimeUtc);

public sealed class GarminDriveScanner
{
    public IReadOnlyList<GarminDriveInfo> ScanMountedDrives()
    {
        var candidateRoots = new HashSet<string>(StringComparer.Ordinal);

        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.IsReady && !string.IsNullOrWhiteSpace(drive.RootDirectory.FullName))
                {
                    candidateRoots.Add(drive.RootDirectory.FullName);
                }
            }
        }
        catch
        {
            // Ignore restricted drive enumeration errors.
        }

        // On macOS, USB devices are typically mounted under /Volumes/<Name>.
        if (OperatingSystem.IsMacOS() && Directory.Exists("/Volumes"))
        {
            try
            {
                foreach (var dir in Directory.GetDirectories("/Volumes"))
                {
                    candidateRoots.Add(dir);
                }
            }
            catch
            {
                // Ignore restricted directory enumeration errors.
            }
        }

        var results = new List<GarminDriveInfo>();
        foreach (var root in candidateRoots.OrderBy(r => r, StringComparer.OrdinalIgnoreCase))
        {
            var info = InspectDirectory(root);
            if (info is not null)
            {
                results.Add(info);
            }
        }

        return results;
    }

    public GarminDriveInfo? InspectDirectory(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
        {
            return null;
        }

        var garminDir = FindChildDirectoryIgnoreCase(rootPath, "GARMIN");
        if (garminDir is null)
        {
            return null;
        }

        var sportsDir = FindChildDirectoryIgnoreCase(garminDir, "Sports");
        if (sportsDir is null)
        {
            return null;
        }

        var newFilesDir = FindChildDirectoryIgnoreCase(garminDir, "NewFiles")
                          ?? Path.Combine(garminDir, "NewFiles");

        var profiles = Directory.GetFiles(sportsDir, "*.fit", SearchOption.TopDirectoryOnly)
            .Select(p => new FileInfo(p))
            .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Select(f => new GarminProfileFile(f.Name, f.FullName, f.Length, f.LastWriteTimeUtc))
            .ToList();

        var label = Path.GetFileName(rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(label))
        {
            label = rootPath;
        }

        return new GarminDriveInfo(rootPath, label, sportsDir, newFilesDir, profiles);
    }

    private static string? FindChildDirectoryIgnoreCase(string parent, string targetName)
    {
        try
        {
            return Directory.GetDirectories(parent)
                .FirstOrDefault(d => string.Equals(Path.GetFileName(d), targetName, StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return null;
        }
    }
}
