using Dynastream.Fit;

namespace EdgeProfileEditor.Core;

public sealed record FitCloneResult(
    byte[] Bytes,
    string SuggestedFileName,
    string NewProfileName,
    bool IntegrityOk,
    bool HasFileId,
    bool SportNameUpdated,
    FitDiffResult Diff);

public static class FitProfileCloner
{
    public static FitCloneResult Clone(byte[] sourceBytes, string newProfileName, string? baseFileName = null)
    {
        ArgumentNullException.ThrowIfNull(sourceBytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(newProfileName);

        var trimmedName = newProfileName.Trim();
        var originalDoc = FitInspector.DecodeDocument(sourceBytes);
        if (!originalDoc.IsFit)
        {
            throw new InvalidDataException("Source data is not a valid FIT file.");
        }

        if (!originalDoc.HasFileId)
        {
            throw new InvalidDataException("Source FIT file is missing a required file_id message.");
        }

        var updatedMessages = new List<Mesg>(originalDoc.RawMessages.Count);
        var sportNameUpdated = false;

        foreach (var mesg in originalDoc.RawMessages)
        {
            if (mesg.Num == MesgNum.Sport)
            {
                var sportMesg = new SportMesg(mesg);
                sportMesg.SetName(trimmedName);
                updatedMessages.Add(sportMesg);
                sportNameUpdated = true;
            }
            else
            {
                updatedMessages.Add(new Mesg(mesg));
            }
        }

        var outputBytes = FitRoundTripper.Encode(updatedMessages);
        var before = FitInspector.Inspect(originalDoc);
        var after = FitInspector.Inspect(outputBytes);
        var diff = FitDiff.Compare(before, after);

        var suggestedFileName = BuildSafeFileName(trimmedName, baseFileName);

        return new FitCloneResult(
            Bytes: outputBytes,
            SuggestedFileName: suggestedFileName,
            NewProfileName: trimmedName,
            IntegrityOk: after.IntegrityOk,
            HasFileId: after.HasFileId,
            SportNameUpdated: sportNameUpdated,
            Diff: diff);
    }

    public static string BuildSafeFileName(string profileName, string? fallbackBaseName = null)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var cleaned = new string(profileName
            .Where(c => !invalidChars.Contains(c) && (char.IsLetterOrDigit(c) || c is '-' or '_' or ' '))
            .ToArray())
            .Trim()
            .Replace(' ', '_');

        if (string.IsNullOrWhiteSpace(cleaned))
        {
            var fallback = Path.GetFileNameWithoutExtension(fallbackBaseName ?? "profile");
            cleaned = $"{fallback}_clone";
        }

        return cleaned.EndsWith(".fit", StringComparison.OrdinalIgnoreCase)
            ? cleaned
            : $"{cleaned}.fit";
    }
}
