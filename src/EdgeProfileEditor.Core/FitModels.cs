using Dynastream.Fit;

namespace EdgeProfileEditor.Core;

public sealed record FitFieldDto(
    byte FieldNum,
    string Name,
    string TypeName,
    string DisplayValue,
    int ValueCount,
    IReadOnlyList<string> Values,
    bool IsDeveloperField = false,
    byte? DeveloperDataIndex = null);

public sealed record FitMessageDto(
    int Index,
    ushort GlobalMesgNum,
    string Name,
    byte LocalNum,
    IReadOnlyList<FitFieldDto> Fields);

public sealed record FitInspectionResult(
    string? FileName,
    long ByteLength,
    bool IsFit,
    bool IntegrityOk,
    bool HasFileId,
    ushort? FileType,
    ushort? Manufacturer,
    ushort? Product,
    uint? SerialNumber,
    int MessageCount,
    int UnknownMessageCount,
    IReadOnlyList<FitMessageDto> Messages);

public sealed record FitDocument(
    IReadOnlyList<Mesg> RawMessages,
    long OriginalByteLength,
    bool IsFit,
    bool IntegrityOk,
    bool HasFileId);

public enum FitDiffStatus
{
    Unchanged,
    Added,
    Removed,
    Modified
}

public sealed record FitFieldDiff(
    byte FieldNum,
    string Name,
    bool IsDeveloperField,
    FitDiffStatus Status,
    string? BeforeValue,
    string? AfterValue);

public sealed record FitMessageDiff(
    int Index,
    ushort GlobalMesgNum,
    string Name,
    FitDiffStatus Status,
    IReadOnlyList<FitFieldDiff> FieldDiffs);

public sealed record FitDiffResult(
    int BeforeMessageCount,
    int AfterMessageCount,
    int AddedMessages,
    int RemovedMessages,
    int ModifiedMessages,
    int UnchangedMessages,
    IReadOnlyList<FitMessageDiff> MessageDiffs)
{
    public bool HasChanges => AddedMessages > 0 || RemovedMessages > 0 || ModifiedMessages > 0;
}

public sealed record FitRoundTripResult(
    byte[] Bytes,
    long OriginalByteLength,
    long OutputByteLength,
    int OriginalMessageCount,
    int OutputMessageCount,
    bool IntegrityOk,
    bool HasFileId,
    bool IsMessageEquivalent,
    FitDiffResult Diff);
