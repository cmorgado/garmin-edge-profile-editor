using System.Text;
using Dynastream.Fit;
using EdgeProfileEditor.Core;

namespace EdgeProfileEditor.Core.Tests;

public class FitScreenCodecTests
{
    private static readonly IReadOnlyList<DataFieldDefinition> SampleCatalog =
    [
        new() { Id = 1001, Name = "Speed", Category = "Speed", FitFieldId = 48 },
        new() { Id = 2002, Name = "3s Avg Power", Category = "Power", FitFieldId = 79 },
        new() { Id = 3001, Name = "Heart Rate", Category = "Heart Rate", FitFieldId = 13 },
        new() { Id = 4001, Name = "Cadence", Category = "Cadence", FitFieldId = 3 },
        new() { Id = 5001, Name = "Distance", Category = "Distance", FitFieldId = 6 },
        new() { Id = 6001, Name = "Timer", Category = "Timer", FitFieldId = 56 },
        new() { Id = 8004, Name = "Distance Ahead", Category = "Navigation", FitFieldId = 62 },
        new() { Id = 9999, Name = "Unmapped Metric", Category = "Power", FitFieldId = null }
    ];

    private static readonly IReadOnlyList<ScreenTemplateDefinition> SampleTemplates =
    [
        new()
        {
            TemplateId = "2-field", Name = "2 Fields", Category = "data", FitLayoutCode = 0, FitFieldCount = 2,
            Slots = [new() { SlotIndex = 0, Size = "full" }, new() { SlotIndex = 1, Size = "full" }]
        },
        new()
        {
            TemplateId = "6-field-a", Name = "6 Fields (Layout A)", Category = "data", FitLayoutCode = 0, FitFieldCount = 6,
            Slots = Enumerable.Range(0, 6).Select(i => new ScreenSlotTemplate { SlotIndex = i, Size = "half" }).ToList()
        },
        new()
        {
            TemplateId = "map", Name = "Map", Category = "special", FitLayoutCode = 0, FitFieldCount = 2, HasOverlay = true,
            Slots = [new() { SlotIndex = 0, Size = "half" }, new() { SlotIndex = 1, Size = "half" }]
        },
        new()
        {
            TemplateId = "special-screen", Name = "Special Screen", Category = "special", FitLayoutCode = 0, FitFieldCount = 0, HasOverlay = true,
            Slots = []
        }
    ];

    private static byte[] BuildSyntheticEdge830Profile()
    {
        var messages = new List<Mesg>();

        var fileId = new FileIdMesg();
        fileId.SetType(Dynastream.Fit.File.Settings);
        fileId.SetManufacturer(Manufacturer.Garmin);
        fileId.SetProduct(3122); // Edge 830
        fileId.SetSerialNumber(123456789);
        messages.Add(fileId);

        var sport = new SportMesg();
        sport.SetSport(Sport.Cycling);
        sport.SetSubSport(SubSport.Cyclocross);
        sport.SetName("CICLOCROSS");
        messages.Add(sport);

        var baseFit = FitRoundTripper.Encode(messages);
        var headerSize = baseFit[0];
        var existingDataSize = BitConverter.ToInt32(baseFit, 4);
        var existingData = baseFit.AsSpan(headerSize, existingDataSize).ToArray();

        using var extra = new MemoryStream();
        using var bw = new BinaryWriter(extra);

        // Definition message for global=14 (local 10 -> 0x4A)
        bw.Write((byte)0x4A);
        bw.Write((byte)0x00); // reserved
        bw.Write((byte)0x00); // little-endian
        bw.Write((ushort)FitScreenCodec.ScreenMesgNum);
        bw.Write((byte)11);   // 11 fields matching real Edge 830 global=14
        bw.Write((byte)6);   bw.Write((byte)16); bw.Write((byte)0x07); // f6 string[16]
        bw.Write((byte)7);   bw.Write((byte)20); bw.Write((byte)0x84); // f7 uint16[10]
        bw.Write((byte)254); bw.Write((byte)2);  bw.Write((byte)0x84); // f254 uint16
        bw.Write((byte)1);   bw.Write((byte)1);  bw.Write((byte)0x00); // f1 enum
        bw.Write((byte)3);   bw.Write((byte)1);  bw.Write((byte)0x02); // f3 uint8
        bw.Write((byte)4);   bw.Write((byte)10); bw.Write((byte)0x02); // f4 uint8[10]
        bw.Write((byte)8);   bw.Write((byte)1);  bw.Write((byte)0x00); // f8 enum
        bw.Write((byte)9);   bw.Write((byte)1);  bw.Write((byte)0x02); // f9 uint8
        bw.Write((byte)10);  bw.Write((byte)1);  bw.Write((byte)0x00); // f10 enum
        bw.Write((byte)11);  bw.Write((byte)1);  bw.Write((byte)0x00); // f11 enum
        bw.Write((byte)12);  bw.Write((byte)1);  bw.Write((byte)0x00); // f12 enum

        // Slot 0: Enabled Data Screen (order 0, 6 fields: 62, 13, 6, 79, 3, 56)
        WriteScreenRecord(bw, 0x0A, slotIdx: 0, enabled: 1, fieldCount: 6,
            fieldIds: [62, 13, 6, 79, 3, 56, 65535, 65535, 65535, 65535], layout: 0, order: 0, screenType: 0);

        // Slot 1: Enabled Special Screen (order 2, 2 overlay fields: 48, 6)
        WriteScreenRecord(bw, 0x0A, slotIdx: 1, enabled: 1, fieldCount: 2,
            fieldIds: [48, 6, 65535, 65535, 65535, 65535, 65535, 65535, 65535, 65535], layout: 0, order: 2, screenType: 74);

        // Slot 2: Enabled Special Screen with 0 fields (order 1)
        WriteScreenRecord(bw, 0x0A, slotIdx: 2, enabled: 1, fieldCount: 0,
            fieldIds: [65535, 65535, 65535, 65535, 65535, 65535, 65535, 65535, 65535, 65535], layout: 0, order: 1, screenType: 25);

        // Slot 3: Enabled Data Screen with unmapped raw FIT field 409 (order 3, 2 fields: 79, 409)
        WriteScreenRecord(bw, 0x0A, slotIdx: 3, enabled: 1, fieldCount: 2,
            fieldIds: [79, 409, 65535, 65535, 65535, 65535, 65535, 65535, 65535, 65535], layout: 0, order: 3, screenType: 1);

        // Slot 4: Disabled screen (f1 = 0)
        WriteScreenRecord(bw, 0x0A, slotIdx: 4, enabled: 0, fieldCount: 2,
            fieldIds: [13, 3, 65535, 65535, 65535, 65535, 65535, 65535, 65535, 65535], layout: 0, order: 255, screenType: 255);

        // Slot 5: Unused screen slot (f1 = 255)
        WriteScreenRecord(bw, 0x0A, slotIdx: 5, enabled: 255, fieldCount: 255,
            fieldIds: [65535, 65535, 65535, 65535, 65535, 65535, 65535, 65535, 65535, 65535], layout: 255, order: 255, screenType: 255);

        // Extra undocumented non-screen message (global=280, local 11 -> 0x4B)
        bw.Write((byte)0x4B);
        bw.Write((byte)0x00);
        bw.Write((byte)0x00);
        bw.Write((ushort)280);
        bw.Write((byte)2);
        bw.Write((byte)254); bw.Write((byte)2); bw.Write((byte)0x84);
        bw.Write((byte)0);   bw.Write((byte)1); bw.Write((byte)0x00);

        bw.Write((byte)0x0B);
        bw.Write((ushort)0);
        bw.Write((byte)42);

        var combinedData = new byte[existingData.Length + extra.Length];
        Buffer.BlockCopy(existingData, 0, combinedData, 0, existingData.Length);
        Buffer.BlockCopy(extra.ToArray(), 0, combinedData, existingData.Length, (int)extra.Length);

        var header = baseFit.AsSpan(0, headerSize).ToArray();
        BitConverter.TryWriteBytes(header.AsSpan(4, 4), combinedData.Length);
        if (headerSize == 14)
        {
            var headerCrc = ComputeFitCrc(header.AsSpan(0, 12));
            BitConverter.TryWriteBytes(header.AsSpan(12, 2), headerCrc);
        }

        var output = new byte[header.Length + combinedData.Length + 2];
        Buffer.BlockCopy(header, 0, output, 0, header.Length);
        Buffer.BlockCopy(combinedData, 0, output, header.Length, combinedData.Length);
        var fileCrc = ComputeFitCrc(output.AsSpan(0, header.Length + combinedData.Length));
        BitConverter.TryWriteBytes(output.AsSpan(header.Length + combinedData.Length, 2), fileCrc);
        return output;
    }

    private static void WriteScreenRecord(
        BinaryWriter bw,
        byte localHeader,
        ushort slotIdx,
        byte enabled,
        byte fieldCount,
        ushort[] fieldIds,
        byte layout,
        byte order,
        byte screenType)
    {
        bw.Write(localHeader);
        bw.Write(new byte[16]); // empty f6 string
        foreach (var id in fieldIds) bw.Write(id);
        bw.Write(slotIdx);
        bw.Write(enabled);
        bw.Write(fieldCount);
        for (byte i = 0; i < 10; i++) bw.Write(enabled == 255 ? (byte)255 : (byte)(i + 1));
        bw.Write(layout);
        bw.Write(order);
        bw.Write(screenType);
        bw.Write(enabled == 255 ? (byte)255 : (byte)1);
        bw.Write(enabled == 255 ? (byte)255 : (byte)0);
    }

    private static ushort ComputeFitCrc(ReadOnlySpan<byte> bytes)
    {
        ushort[] crcTable =
        [
            0x0000, 0xCC01, 0xD801, 0x1400, 0xF001, 0x3C00, 0x2800, 0xE401,
            0xA001, 0x6C00, 0x7800, 0xB401, 0x5000, 0x9C01, 0x8801, 0x4400
        ];
        ushort crc = 0;
        foreach (var b in bytes)
        {
            var tmp = crcTable[crc & 0xF];
            crc = (ushort)((crc >> 4) & 0x0FFF);
            crc = (ushort)(crc ^ tmp ^ crcTable[b & 0xF]);
            tmp = crcTable[crc & 0xF];
            crc = (ushort)((crc >> 4) & 0x0FFF);
            crc = (ushort)(crc ^ tmp ^ crcTable[(b >> 4) & 0xF]);
        }
        return crc;
    }

    [Fact]
    public void Extract_OrdersEnabledScreensMapsKnownFieldsAndPreservesRawIds()
    {
        var bytes = BuildSyntheticEdge830Profile();

        var profile = FitScreenCodec.Extract(bytes, SampleCatalog, SampleTemplates);

        Assert.Equal("CICLOCROSS", profile.ProfileName);
        Assert.Equal((ushort)3122, profile.ProductId);
        Assert.Equal("x30", profile.InferredGeneration);
        Assert.Equal("edge830", profile.InferredDeviceId);
        Assert.Equal(4, profile.EnabledScreenCount);
        Assert.Equal(1, profile.DisabledScreenCount);
        Assert.Equal(1, profile.UnusedScreenCount);

        // Verify display order (f9: 0, 1, 2, 3)
        Assert.Equal((ushort)0, profile.Screens[0].FitSlotIndex);
        Assert.Equal((ushort)2, profile.Screens[1].FitSlotIndex); // order 1 (0-field special)
        Assert.Equal((ushort)1, profile.Screens[2].FitSlotIndex); // order 2 (2-field special)
        Assert.Equal((ushort)3, profile.Screens[3].FitSlotIndex); // order 3 (data with raw 409)

        // Screen 0 mapped fields: 62, 13, 6, 79, 3, 56
        Assert.Equal(8004, profile.Screens[0].SlotFieldIds[0]); // Distance Ahead
        Assert.Equal(3001, profile.Screens[0].SlotFieldIds[1]); // Heart Rate
        Assert.Equal(5001, profile.Screens[0].SlotFieldIds[2]); // Distance
        Assert.Equal(2002, profile.Screens[0].SlotFieldIds[3]); // 3s Avg Power
        Assert.Equal(4001, profile.Screens[0].SlotFieldIds[4]); // Cadence
        Assert.Equal(6001, profile.Screens[0].SlotFieldIds[5]); // Timer

        // Special screens
        Assert.Equal("special-screen", profile.Screens[1].TemplateId);
        Assert.Equal("map", profile.Screens[2].TemplateId);
        Assert.Equal(1001, profile.Screens[2].SlotFieldIds[0]); // Speed (48)
        Assert.Equal(5001, profile.Screens[2].SlotFieldIds[1]); // Distance (6)

        // Unmapped raw FIT field ID 409 preserved
        Assert.Equal(2002, profile.Screens[3].SlotFieldIds[0]);
        Assert.Equal((ushort)409, profile.Screens[3].SlotRawFitFieldIds[1]);
    }

    [Fact]
    public void ApplyAndEncode_PatchesEditsReordersAddsDisablesAndPreservesNonScreenMessages()
    {
        var bytes = BuildSyntheticEdge830Profile();
        var profile = FitScreenCodec.Extract(bytes, SampleCatalog, SampleTemplates);
        var screens = profile.Screens.ToList();

        // Edit slot 0 on Screen 0 from Distance Ahead (8004) -> Speed (1001)
        screens[0].SlotFieldIds[0] = 1001;

        // Remove Screen 1 (slot 2) -> should be disabled (f1 = 0)
        screens.RemoveAt(1);

        // Add a brand-new screen -> should claim unused slot 5
        screens.Add(new EditorScreen
        {
            Name = "Race",
            TemplateId = "2-field",
            SlotFieldIds = new Dictionary<int, int?> { [0] = 2002, [1] = 3001 }
        });

        var fieldsById = SampleCatalog.ToDictionary(f => f.Id);
        var templatesById = SampleTemplates.ToDictionary(t => t.TemplateId);

        var exported = FitScreenCodec.ApplyAndEncode(
            profile.Document,
            "CX Edited",
            screens,
            fieldsById,
            templatesById);

        Assert.True(exported.IntegrityOk);
        Assert.True(exported.HasFileId);
        Assert.Equal("CX_Edited.fit", exported.SuggestedFileName);

        // Re-extract from exported bytes and verify all edits & preservations
        var reloaded = FitScreenCodec.Extract(exported.Bytes, SampleCatalog, SampleTemplates);
        Assert.Equal("CX Edited", reloaded.ProfileName);
        Assert.Equal(4, reloaded.EnabledScreenCount);  // 4 - 1 removed + 1 added
        Assert.Equal(2, reloaded.DisabledScreenCount); // 1 originally disabled + 1 removed
        Assert.Equal(0, reloaded.UnusedScreenCount);   // slot 5 was claimed

        // Verify edited slot 0 is now Speed (1001 -> FIT 48)
        Assert.Equal(1001, reloaded.Screens[0].SlotFieldIds[0]);
        // Verify raw FIT field 409 survived round-trip untouched
        Assert.Equal((ushort)409, reloaded.Screens[2].SlotRawFitFieldIds[1]);
        // Verify added screen was persisted in slot 5
        Assert.Equal((ushort)5, reloaded.Screens[3].FitSlotIndex);
        Assert.Equal(2002, reloaded.Screens[3].SlotFieldIds[0]);
        Assert.Equal(3001, reloaded.Screens[3].SlotFieldIds[1]);

        // Verify non-screen undocumented message #280 is still intact
        var extraMesg = reloaded.Document.RawMessages.Single(m => m.Num == 280);
        Assert.Equal((byte)42, Convert.ToByte(extraMesg.GetFieldValue(0)));
    }

    [Fact]
    public void ApplyAndEncode_RejectsUnmappedSyntheticCatalogField()
    {
        var bytes = BuildSyntheticEdge830Profile();
        var profile = FitScreenCodec.Extract(bytes, SampleCatalog, SampleTemplates);
        var screens = profile.Screens.ToList();

        // Place unmapped catalog field 9999 (FitFieldId == null) into slot 0
        screens[0].SlotFieldIds[0] = 9999;

        var fieldsById = SampleCatalog.ToDictionary(f => f.Id);
        var templatesById = SampleTemplates.ToDictionary(t => t.TemplateId);

        // Validator should warn when requireFitFieldIds is true
        var warnings = EditorValidator.ValidateScreens(screens, templatesById, fieldsById, "x30", requireFitFieldIds: true);
        Assert.Contains(warnings, w => w.FieldId == 9999);

        // Export must refuse to write synthetic ID 9999
        Assert.Throws<InvalidOperationException>(() =>
            FitScreenCodec.ApplyAndEncode(profile.Document, "CX", screens, fieldsById, templatesById));
    }

    [Fact]
    public void Extract_ThrowsInvalidDataExceptionForNonFitBytes()
    {
        Assert.Throws<InvalidDataException>(() =>
            FitScreenCodec.Extract(Encoding.UTF8.GetBytes("not a fit file"), SampleCatalog, SampleTemplates));
    }

    [Theory]
    [InlineData((ushort)3122, "edge830", "x30")]
    [InlineData((ushort)3350, "edge830", "x30")]
    [InlineData((ushort)3121, "edge530", "x30")]
    [InlineData((ushort)3349, "edge530", "x30")]
    [InlineData((ushort)3843, "edge1040", "x40")]
    [InlineData((ushort)4305, "edge1040", "x40")]
    [InlineData((ushort)4062, "edge840", "x40")]
    [InlineData((ushort)4440, "edge1050", "x50")]
    [InlineData((ushort)4633, "edge550", "x50")]
    [InlineData((ushort)4634, "edge850", "x50")]
    [InlineData((ushort)4962, "edge1060", "x50")]
    [InlineData((ushort)2600, "edge820", "x30")]
    [InlineData((ushort)3813, "edge130plus", "x30")]
    public void InferDeviceId_MapsKnownGarminProductIds(ushort productId, string expectedDevice, string expectedGen)
    {
        Assert.Equal(expectedDevice, FitScreenCodec.InferDeviceId(productId));
        Assert.Equal(expectedGen, FitScreenCodec.InferGeneration(productId));
    }

    [Fact]
    public void FormatAnnotatedFieldValue_AnnotatesScreenFieldsAndSpecialScreens()
    {
        var fieldNames = new Dictionary<int, string>
        {
            [62] = "Distance Ahead",
            [13] = "Heart Rate",
            [79] = "3s Avg Power"
        };
        var deviceNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["edge830"] = "Edge 830"
        };

        Assert.Equal("screen_config", FitScreenCodec.GetDisplayMessageName(14, "unknown"));
        Assert.Equal("data_fields", FitScreenCodec.GetDisplayFieldName(14, 7, "unknown"));
        Assert.Equal("screen_type", FitScreenCodec.GetDisplayFieldName(14, 10, "unknown"));

        Assert.Equal(
            "[62 (Distance Ahead), 13 (Heart Rate), 87 (Unknown), 65535 (Empty)]",
            FitScreenCodec.FormatAnnotatedFieldValue(14, 7, "[62, 13, 87, 65535]", fieldNames, deviceNames));

        Assert.Equal("104 (ClimbPro)", FitScreenCodec.FormatAnnotatedFieldValue(14, 10, "104", fieldNames, deviceNames));
        Assert.Equal("0 (Data Screen 1)", FitScreenCodec.FormatAnnotatedFieldValue(14, 10, "0", fieldNames, deviceNames));
        Assert.Equal("1 (Enabled)", FitScreenCodec.FormatAnnotatedFieldValue(14, 1, "1", fieldNames, deviceNames));
        Assert.Equal("255 (Auto)", FitScreenCodec.FormatAnnotatedFieldValue(14, 9, "255", fieldNames, deviceNames));
        Assert.Equal("3122 (Edge 830)", FitScreenCodec.FormatAnnotatedFieldValue(0, 2, "3122", fieldNames, deviceNames));
    }
}
