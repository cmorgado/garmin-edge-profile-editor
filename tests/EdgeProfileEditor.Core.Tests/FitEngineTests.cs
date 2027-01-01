using Dynastream.Fit;
using EdgeProfileEditor.Core;

namespace EdgeProfileEditor.Core.Tests;

public class FitEngineTests
{
    private static byte[] CreateSampleProfileFit(
        string profileName = "Road",
        bool includeUnknownMessage = true,
        bool includeExtraField = false)
    {
        var messages = new List<Mesg>();

        var fileId = new FileIdMesg();
        fileId.SetType(Dynastream.Fit.File.Sport);
        fileId.SetManufacturer(Manufacturer.Garmin);
        fileId.SetProduct(3122); // Edge 830 product ID
        fileId.SetSerialNumber(123456789u);
        messages.Add(fileId);

        var sport = new SportMesg();
        sport.SetSport(Sport.Cycling);
        sport.SetSubSport(SubSport.Road);
        sport.SetName(profileName);
        messages.Add(sport);

        var baseFit = FitRoundTripper.Encode(messages);
        if (!includeUnknownMessage)
        {
            return baseFit;
        }

        // Append an undocumented message (global mesg num 250) directly in FIT binary wire format
        // to verify Decode -> MesgEvent -> FitInspector -> FitRoundTripper preserves unknown messages/fields.
        return AppendRawUnknownMessage(baseFit, globalMesgNum: 250, includeExtraField);
    }

    private static byte[] AppendRawUnknownMessage(byte[] fitBytes, ushort globalMesgNum, bool includeExtraField)
    {
        var headerSize = fitBytes[0];
        var existingDataSize = BitConverter.ToInt32(fitBytes, 4);
        var existingData = fitBytes.AsSpan(headerSize, existingDataSize).ToArray();

        using var extra = new MemoryStream();
        using var bw = new BinaryWriter(extra);

        // Definition message for local mesg num 15 (0x40 | 0x0F = 0x4F)
        bw.Write((byte)0x4F);
        bw.Write((byte)0x00); // reserved
        bw.Write((byte)0x00); // little-endian
        bw.Write(globalMesgNum);
        byte fieldCount = includeExtraField ? (byte)3 : (byte)2;
        bw.Write(fieldCount);

        // Field 1: uint16 (size 2, base type 0x84)
        bw.Write((byte)1);
        bw.Write((byte)2);
        bw.Write((byte)0x84);

        // Field 2: uint8 (size 1, base type 0x02)
        bw.Write((byte)2);
        bw.Write((byte)1);
        bw.Write((byte)0x02);

        if (includeExtraField)
        {
            // Field 9: uint16 (size 2, base type 0x84)
            bw.Write((byte)9);
            bw.Write((byte)2);
            bw.Write((byte)0x84);
        }

        // Data message for local mesg num 15
        bw.Write((byte)0x0F);
        bw.Write((ushort)1001);
        bw.Write((byte)42);
        if (includeExtraField)
        {
            bw.Write((ushort)2001);
        }

        var extraBytes = extra.ToArray();
        var newDataSize = existingData.Length + extraBytes.Length;

        var header = fitBytes.AsSpan(0, headerSize).ToArray();
        BitConverter.GetBytes(newDataSize).CopyTo(header, 4);
        if (headerSize == 14)
        {
            ushort headerCrc = 0;
            for (var i = 0; i < 12; i++)
            {
                headerCrc = CalcCrc16(headerCrc, header[i]);
            }
            BitConverter.GetBytes(headerCrc).CopyTo(header, 12);
        }

        using var combined = new MemoryStream();
        combined.Write(header);
        combined.Write(existingData);
        combined.Write(extraBytes);

        var body = combined.ToArray();
        ushort fileCrc = 0;
        for (var i = 0; i < body.Length; i++)
        {
            fileCrc = CalcCrc16(fileCrc, body[i]);
        }

        combined.Write(BitConverter.GetBytes(fileCrc));
        return combined.ToArray();
    }

    private static ushort CalcCrc16(ushort crc, byte b)
    {
        ushort[] crcTable =
        [
            0x0000, 0xCC01, 0xD801, 0x1400, 0xF001, 0x3C00, 0x2800, 0xE401,
            0xA001, 0x6C00, 0x7800, 0xB401, 0x5000, 0x9C01, 0x8801, 0x4400
        ];

        var tmp = crcTable[crc & 0xF];
        crc = (ushort)((crc >> 4) & 0x0FFF);
        crc = (ushort)(crc ^ tmp ^ crcTable[b & 0xF]);

        tmp = crcTable[crc & 0xF];
        crc = (ushort)((crc >> 4) & 0x0FFF);
        crc = (ushort)(crc ^ tmp ^ crcTable[(b >> 4) & 0xF]);

        return crc;
    }

    [Fact]
    public void Inspect_ReadsFileIdKnownAndUnknownMessages()
    {
        var bytes = CreateSampleProfileFit(profileName: "Gravel", includeUnknownMessage: true);

        var result = FitInspector.Inspect(bytes, "Gravel.fit");

        Assert.True(result.IsFit);
        Assert.True(result.IntegrityOk);
        Assert.True(result.HasFileId);
        Assert.Equal("Gravel.fit", result.FileName);
        Assert.Equal(3, result.MessageCount);
        Assert.Equal(1, result.UnknownMessageCount);
        Assert.Equal((ushort)Manufacturer.Garmin, result.Manufacturer);
        Assert.Equal((ushort)3122, result.Product);
        Assert.Equal(123456789u, result.SerialNumber);

        var unknown = result.Messages.Single(m => m.GlobalMesgNum == 250);
        Assert.Equal("1001", unknown.Fields.Single(f => f.FieldNum == 1).DisplayValue);
        Assert.Equal("42", unknown.Fields.Single(f => f.FieldNum == 2).DisplayValue);
    }

    [Fact]
    public void ToJson_ProducesValidStructuredOutput()
    {
        var bytes = CreateSampleProfileFit();
        var inspection = FitInspector.Inspect(bytes, "Road.fit");

        var json = FitInspector.ToJson(inspection);

        Assert.Contains("\"FileName\": \"Road.fit\"", json);
        Assert.Contains("\"GlobalMesgNum\": 250", json);
        Assert.Contains("\"HasFileId\": true", json);
    }

    [Fact]
    public void RoundTrip_PreservesAllMessagesIncludingUnknownFields()
    {
        var originalBytes = CreateSampleProfileFit(profileName: "Endurance", includeUnknownMessage: true, includeExtraField: true);

        var rt = FitRoundTripper.RoundTrip(originalBytes);

        Assert.True(rt.IntegrityOk);
        Assert.True(rt.HasFileId);
        Assert.True(rt.IsMessageEquivalent);
        Assert.Equal(rt.OriginalMessageCount, rt.OutputMessageCount);
        Assert.False(rt.Diff.HasChanges);
        Assert.Equal(rt.OriginalMessageCount, rt.Diff.UnchangedMessages);
    }

    [Fact]
    public void Diff_DetectsModifiedAddedAndRemovedItems()
    {
        var before = CreateSampleProfileFit(profileName: "Road", includeUnknownMessage: true, includeExtraField: false);
        var after = CreateSampleProfileFit(profileName: "Road Race", includeUnknownMessage: true, includeExtraField: true);

        var diff = FitDiff.Compare(before, after);

        Assert.True(diff.HasChanges);
        Assert.Equal(1, diff.UnchangedMessages); // file_id unchanged
        Assert.Equal(2, diff.ModifiedMessages);  // sport name + unknown_250 extra field

        var sportDiff = diff.MessageDiffs.Single(m => m.GlobalMesgNum == MesgNum.Sport);
        Assert.Equal(FitDiffStatus.Modified, sportDiff.Status);
        var nameField = sportDiff.FieldDiffs.Single(f => f.Status == FitDiffStatus.Modified);
        Assert.Equal("Road", nameField.BeforeValue);
        Assert.Equal("Road Race", nameField.AfterValue);

        var unknownDiff = diff.MessageDiffs.Single(m => m.GlobalMesgNum == 250);
        Assert.Equal(FitDiffStatus.Modified, unknownDiff.Status);
        var addedField = unknownDiff.FieldDiffs.Single(f => f.Status == FitDiffStatus.Added);
        Assert.Equal((byte)9, addedField.FieldNum);
        Assert.Equal("2001", addedField.AfterValue);
    }

    [Fact]
    public void Diff_DetectsRemovedTrailingMessage()
    {
        var before = CreateSampleProfileFit(includeUnknownMessage: true);
        var after = CreateSampleProfileFit(includeUnknownMessage: false);

        var diff = FitDiff.Compare(before, after);

        Assert.True(diff.HasChanges);
        Assert.Equal(1, diff.RemovedMessages);
        Assert.Equal(FitDiffStatus.Removed, diff.MessageDiffs.Last().Status);
        Assert.Equal((ushort)250, diff.MessageDiffs.Last().GlobalMesgNum);
    }

    [Fact]
    public void NonFitBytes_HandledGracefully()
    {
        var garbage = "not a fit file"u8.ToArray();

        var inspection = FitInspector.Inspect(garbage, "bad.fit");
        Assert.False(inspection.IsFit);
        Assert.False(inspection.IntegrityOk);
        Assert.False(inspection.HasFileId);
        Assert.Equal(0, inspection.MessageCount);

        Assert.Throws<InvalidDataException>(() => FitRoundTripper.RoundTrip(garbage));
    }
}
