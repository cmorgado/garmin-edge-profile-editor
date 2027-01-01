using Dynastream.Fit;
using EdgeProfileEditor.Core;

namespace EdgeProfileEditor.Core.Tests;

public class Phase2ServicesTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase2ServicesTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"EdgeProfileEditorTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static byte[] CreateProfileBytes(string name = "Road")
    {
        var fileId = new FileIdMesg();
        fileId.SetType(Dynastream.Fit.File.Sport);
        fileId.SetManufacturer(Manufacturer.Garmin);
        fileId.SetProduct(3122);
        fileId.SetSerialNumber(987654321u);

        var sport = new SportMesg();
        sport.SetSport(Sport.Cycling);
        sport.SetSubSport(SubSport.Road);
        sport.SetName(name);

        return FitRoundTripper.Encode([fileId, sport]);
    }

    private string CreateMockGarminDrive(params string[] profileNames)
    {
        var driveRoot = Path.Combine(_tempRoot, "GARMIN_MOCK");
        var sportsDir = Path.Combine(driveRoot, "GARMIN", "Sports");
        Directory.CreateDirectory(sportsDir);

        foreach (var name in profileNames)
        {
            var bytes = CreateProfileBytes(name);
            System.IO.File.WriteAllBytes(Path.Combine(sportsDir, $"Cycling{name}.fit"), bytes);
        }

        return driveRoot;
    }

    [Fact]
    public void Scanner_FindsGarminSportsProfilesAndNewFilesPath()
    {
        var driveRoot = CreateMockGarminDrive("Road", "Gravel");
        var scanner = new GarminDriveScanner();

        var drive = scanner.InspectDirectory(driveRoot);

        Assert.NotNull(drive);
        Assert.Equal(2, drive.Profiles.Count);
        Assert.Contains(drive.Profiles, p => p.FileName == "CyclingRoad.fit");
        Assert.Contains(drive.Profiles, p => p.FileName == "CyclingGravel.fit");
        Assert.EndsWith(Path.Combine("GARMIN", "NewFiles"), drive.NewFilesPath, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BackupService_CreatesTimestampedSnapshotAndListsIt()
    {
        var driveRoot = CreateMockGarminDrive("Road", "MTB");
        var backupRoot = Path.Combine(_tempRoot, "backups");
        var scanner = new GarminDriveScanner();
        var drive = scanner.InspectDirectory(driveRoot)!;
        var backupService = new FitBackupService(backupRoot);

        var stamp = new System.DateTime(2027, 1, 1, 17, 0, 0, DateTimeKind.Utc);
        var snapshot = backupService.BackupAllProfiles(drive, stamp);

        Assert.Equal("20270101-170000", snapshot.TimestampFolder);
        Assert.Equal(2, snapshot.Files.Count);
        Assert.True(System.IO.File.Exists(Path.Combine(snapshot.FullPath, "CyclingRoad.fit")));
        Assert.True(System.IO.File.Exists(Path.Combine(snapshot.FullPath, "CyclingMTB.fit")));

        var listed = backupService.ListSnapshots();
        Assert.Single(listed);
        Assert.Equal("20270101-170000", listed[0].TimestampFolder);
    }

    [Fact]
    public void Cloner_UpdatesProfileNameAndPassesIntegrityCheck()
    {
        var original = CreateProfileBytes("Road");

        var clone = FitProfileCloner.Clone(original, "Endurance 200k", "CyclingRoad.fit");

        Assert.True(clone.IntegrityOk);
        Assert.True(clone.HasFileId);
        Assert.True(clone.SportNameUpdated);
        Assert.Equal("Endurance_200k.fit", clone.SuggestedFileName);
        Assert.True(clone.Diff.HasChanges);
        Assert.Equal(1, clone.Diff.ModifiedMessages);

        var sportDiff = clone.Diff.MessageDiffs.Single(m => m.GlobalMesgNum == MesgNum.Sport);
        var nameDiff = sportDiff.FieldDiffs.Single(f => f.Status == FitDiffStatus.Modified);
        Assert.Equal("Road", nameDiff.BeforeValue);
        Assert.Equal("Endurance 200k", nameDiff.AfterValue);
    }

    [Fact]
    public void DeployService_WritesToNewFilesAndVerifiesIntegrity()
    {
        var driveRoot = CreateMockGarminDrive("Road");
        var drive = new GarminDriveScanner().InspectDirectory(driveRoot)!;
        var cloned = FitProfileCloner.Clone(CreateProfileBytes("Road"), "FastGroup");

        var deployResult = FitDeployService.DeployToNewFiles(drive, cloned.SuggestedFileName, cloned.Bytes);

        Assert.True(deployResult.IntegrityOk);
        Assert.True(deployResult.HasFileId);
        Assert.True(System.IO.File.Exists(deployResult.DestinationPath));
        Assert.Contains(Path.Combine("GARMIN", "NewFiles"), deployResult.DestinationPath);
    }

    [Fact]
    public void DeployService_RefusesDirectWriteToSportsDirectory()
    {
        var driveRoot = CreateMockGarminDrive("Road");
        var drive = new GarminDriveScanner().InspectDirectory(driveRoot)!;
        var bytes = CreateProfileBytes("Road");

        Assert.Throws<InvalidOperationException>(() =>
            FitDeployService.DeployToDirectory(drive.SportsPath, "CyclingRoad.fit", bytes));
    }

    [Fact]
    public void DeployService_RejectsInvalidFitBytes()
    {
        var newFilesDir = Path.Combine(_tempRoot, "GARMIN", "NewFiles");
        var garbage = "not a fit file"u8.ToArray();

        Assert.Throws<InvalidDataException>(() =>
            FitDeployService.DeployToDirectory(newFilesDir, "bad.fit", garbage));
    }
}
