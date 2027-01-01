using Dynastream.Fit;

namespace EdgeProfileEditor.Core;

public static class FitRoundTripper
{
    public static byte[] Encode(IReadOnlyList<Mesg> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        using var stream = new MemoryStream();
        var encoder = new Encode(ProtocolVersion.V20);
        encoder.Open(stream);

        foreach (var mesg in messages)
        {
            encoder.Write(mesg);
        }

        encoder.Close();
        return stream.ToArray();
    }

    public static FitRoundTripResult RoundTrip(Stream inputStream)
    {
        ArgumentNullException.ThrowIfNull(inputStream);

        using var buffer = new MemoryStream();
        if (inputStream.CanSeek)
        {
            inputStream.Position = 0;
        }
        inputStream.CopyTo(buffer);
        return RoundTrip(buffer.ToArray());
    }

    public static FitRoundTripResult RoundTrip(byte[] inputBytes)
    {
        ArgumentNullException.ThrowIfNull(inputBytes);

        var originalDoc = FitInspector.DecodeDocument(inputBytes);
        if (!originalDoc.IsFit)
        {
            throw new InvalidDataException("Input data is not a valid FIT file.");
        }

        var outputBytes = Encode(originalDoc.RawMessages);
        var beforeInspection = FitInspector.Inspect(originalDoc);
        var afterInspection = FitInspector.Inspect(outputBytes);
        var diff = FitDiff.Compare(beforeInspection, afterInspection);

        return new FitRoundTripResult(
            Bytes: outputBytes,
            OriginalByteLength: inputBytes.LongLength,
            OutputByteLength: outputBytes.LongLength,
            OriginalMessageCount: beforeInspection.MessageCount,
            OutputMessageCount: afterInspection.MessageCount,
            IntegrityOk: afterInspection.IntegrityOk,
            HasFileId: afterInspection.HasFileId,
            IsMessageEquivalent: !diff.HasChanges,
            Diff: diff);
    }
}
