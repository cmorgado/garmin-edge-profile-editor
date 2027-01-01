namespace EdgeProfileEditor.Core;

public sealed record FitDeployResult(
    string DestinationPath,
    long ByteLength,
    bool IntegrityOk,
    bool HasFileId);

public static class FitDeployService
{
    public static FitDeployResult DeployToNewFiles(GarminDriveInfo drive, string fileName, byte[] fitBytes)
    {
        ArgumentNullException.ThrowIfNull(drive);
        return DeployToDirectory(drive.NewFilesPath, fileName, fitBytes);
    }

    public static FitDeployResult DeployToDirectory(string newFilesDirectory, string fileName, byte[] fitBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newFilesDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(fitBytes);

        // Safety rule: NEVER write into GARMIN/Sports/.
        var normalizedDir = Path.GetFullPath(newFilesDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var leafName = Path.GetFileName(normalizedDir);
        if (string.Equals(leafName, "Sports", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Safety block: refusing to deploy directly into GARMIN/Sports/. Always deploy to GARMIN/NewFiles/.");
        }

        var safeFileName = Path.GetFileName(fileName.Trim());
        if (!safeFileName.EndsWith(".fit", StringComparison.OrdinalIgnoreCase))
        {
            safeFileName += ".fit";
        }

        var validation = FitInspector.Inspect(fitBytes, safeFileName);
        if (!validation.IsFit || !validation.IntegrityOk)
        {
            throw new InvalidDataException("Cannot deploy: FIT integrity/CRC-16 validation failed.");
        }

        if (!validation.HasFileId)
        {
            throw new InvalidDataException("Cannot deploy: FIT file is missing a required file_id message.");
        }

        Directory.CreateDirectory(normalizedDir);
        var targetPath = Path.Combine(normalizedDir, safeFileName);
        File.WriteAllBytes(targetPath, fitBytes);

        // Re-read and verify the written file on disk.
        var writtenBytes = File.ReadAllBytes(targetPath);
        var writtenCheck = FitInspector.Inspect(writtenBytes, safeFileName);
        if (!writtenCheck.IsFit || !writtenCheck.IntegrityOk || !writtenCheck.HasFileId)
        {
            throw new IOException($"Post-write verification failed for '{targetPath}'.");
        }

        return new FitDeployResult(
            DestinationPath: targetPath,
            ByteLength: writtenBytes.LongLength,
            IntegrityOk: writtenCheck.IntegrityOk,
            HasFileId: writtenCheck.HasFileId);
    }
}
