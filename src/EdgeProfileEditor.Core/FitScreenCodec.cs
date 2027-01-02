using System.Globalization;
using System.Text;
using Dynastream.Fit;

namespace EdgeProfileEditor.Core;

public sealed record FitScreenProfile(
    FitDocument Document,
    string ProfileName,
    ushort? ProductId,
    string? InferredGeneration,
    string? InferredDeviceId,
    IReadOnlyList<EditorScreen> Screens,
    int EnabledScreenCount,
    int DisabledScreenCount,
    int UnusedScreenCount);

public sealed record FitScreenExportResult(
    byte[] Bytes,
    string SuggestedFileName,
    string ProfileName,
    bool IntegrityOk,
    bool HasFileId,
    FitDiffResult Diff);

public static class FitScreenCodec
{
    public const ushort ScreenMesgNum = 14;
    private const ushort InvalidFieldId = 65535;
    private const byte DisabledValue = 0;
    private const byte EnabledValue = 1;
    private const byte UnusedValue = 255;

    public static FitScreenProfile Extract(
        byte[] sourceBytes,
        IReadOnlyList<DataFieldDefinition> catalog,
        IReadOnlyList<ScreenTemplateDefinition> templates,
        string? fallbackProfileName = null)
    {
        ArgumentNullException.ThrowIfNull(sourceBytes);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(templates);

        var doc = FitInspector.DecodeDocument(sourceBytes);
        if (!doc.IsFit)
        {
            throw new InvalidDataException("Uploaded file is not a valid FIT file.");
        }

        if (!doc.HasFileId)
        {
            throw new InvalidDataException("Uploaded FIT file is missing a required file_id message.");
        }

        ushort? productId = null;
        string? profileName = null;

        foreach (var mesg in doc.RawMessages)
        {
            if (mesg.Num == MesgNum.FileId && productId is null)
            {
                productId = TryReadUInt16(mesg, 2);
            }
            else if (mesg.Num == MesgNum.Sport && string.IsNullOrWhiteSpace(profileName))
            {
                var name = TryReadString(mesg, 3);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    profileName = name;
                }
            }
        }

        profileName ??= string.IsNullOrWhiteSpace(fallbackProfileName)
            ? "Imported Profile"
            : Path.GetFileNameWithoutExtension(fallbackProfileName);

        var catalogByFitId = catalog
            .Where(f => f.FitFieldId.HasValue)
            .GroupBy(f => f.FitFieldId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var enabledEntries = new List<(byte Order, ushort SlotIndex, EditorScreen Screen)>();
        var disabledCount = 0;
        var unusedCount = 0;

        foreach (var mesg in doc.RawMessages)
        {
            if (mesg.Num != ScreenMesgNum)
            {
                continue;
            }

            var enabled = TryReadByte(mesg, 1) ?? UnusedValue;
            if (enabled == DisabledValue)
            {
                disabledCount++;
                continue;
            }

            if (enabled != EnabledValue)
            {
                unusedCount++;
                continue;
            }

            var slotIndex = TryReadUInt16(mesg, 254) ?? 0;
            var fieldCount = Math.Clamp((int)(TryReadByte(mesg, 3) ?? 0), 0, 10);
            var rawName = TryReadString(mesg, 6);
            var rawFieldIds = ReadUInt16Array(mesg, 7);
            var layoutVariant = TryReadByte(mesg, 8) ?? 0;
            var order = TryReadByte(mesg, 9) ?? UnusedValue;
            var screenType = TryReadByte(mesg, 10) ?? 0;

            var isSpecial = screenType >= 20;
            var template = ResolveTemplate(templates, fieldCount, layoutVariant, isSpecial);

            var slotFieldIds = new Dictionary<int, int?>();
            var slotRawFitFieldIds = new Dictionary<int, ushort>();

            var activeSlots = Math.Min(fieldCount, Math.Min(rawFieldIds.Count, template.Slots.Count));
            for (var i = 0; i < activeSlots; i++)
            {
                var fitId = rawFieldIds[i];
                if (fitId == InvalidFieldId)
                {
                    continue;
                }

                if (catalogByFitId.TryGetValue(fitId, out var catalogField))
                {
                    slotFieldIds[i] = catalogField.Id;
                }
                else
                {
                    slotRawFitFieldIds[i] = fitId;
                }
            }

            var displayName = !string.IsNullOrWhiteSpace(rawName)
                ? rawName
                : isSpecial
                    ? GetDefaultSpecialScreenName(screenType, order == UnusedValue)
                    : $"Data Screen {screenType + 1}";

            var screen = new EditorScreen
            {
                Name = displayName,
                TemplateId = template.TemplateId,
                SlotFieldIds = slotFieldIds,
                SlotRawFitFieldIds = slotRawFitFieldIds,
                FitSlotIndex = slotIndex,
                FitScreenType = screenType,
                FitLayoutVariant = layoutVariant,
                IsContextualFitScreen = order == UnusedValue
            };

            enabledEntries.Add((order, slotIndex, screen));
        }

        var orderedScreens = enabledEntries
            .OrderBy(e => e.Order == UnusedValue ? 1 : 0)
            .ThenBy(e => e.Order)
            .ThenBy(e => e.SlotIndex)
            .Select(e => e.Screen)
            .ToList();

        return new FitScreenProfile(
            Document: doc,
            ProfileName: profileName,
            ProductId: productId,
            InferredGeneration: InferGeneration(productId),
            InferredDeviceId: InferDeviceId(productId),
            Screens: orderedScreens,
            EnabledScreenCount: orderedScreens.Count,
            DisabledScreenCount: disabledCount,
            UnusedScreenCount: unusedCount);
    }

    public static FitScreenExportResult ApplyAndEncode(
        FitDocument originalDoc,
        string profileName,
        IReadOnlyList<EditorScreen> screens,
        IReadOnlyDictionary<int, DataFieldDefinition> fieldsById,
        IReadOnlyDictionary<string, ScreenTemplateDefinition> templatesById,
        string? baseFileName = null)
    {
        ArgumentNullException.ThrowIfNull(originalDoc);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(fieldsById);
        ArgumentNullException.ThrowIfNull(templatesById);

        if (!originalDoc.IsFit || !originalDoc.HasFileId)
        {
            throw new InvalidDataException("Original FIT document is invalid or missing file_id.");
        }

        var trimmedName = profileName.Trim();

        // Pre-validate all slots so synthetic catalog IDs are never written to a binary .fit file.
        var unmappedFieldNames = new List<string>();
        var resolvedSlotsPerScreen = new List<(EditorScreen Screen, ScreenTemplateDefinition Template, List<ushort> FieldIds)>(screens.Count);

        foreach (var screen in screens)
        {
            if (!templatesById.TryGetValue(screen.TemplateId, out var template))
            {
                throw new InvalidOperationException($"Unknown screen template '{screen.TemplateId}' on screen '{screen.Name}'.");
            }

            var resolvedIds = new List<ushort>(template.Slots.Count);
            foreach (var slot in template.Slots)
            {
                if (screen.SlotFieldIds.TryGetValue(slot.SlotIndex, out var catalogId) && catalogId.HasValue)
                {
                    if (!fieldsById.TryGetValue(catalogId.Value, out var field))
                    {
                        throw new InvalidOperationException($"Unknown catalog field ID {catalogId.Value} on screen '{screen.Name}'.");
                    }

                    if (!field.FitFieldId.HasValue)
                    {
                        unmappedFieldNames.Add($"'{field.Name}' ({screen.Name})");
                        resolvedIds.Add(InvalidFieldId);
                    }
                    else
                    {
                        resolvedIds.Add((ushort)field.FitFieldId.Value);
                    }
                }
                else if (screen.SlotRawFitFieldIds.TryGetValue(slot.SlotIndex, out var rawFitId))
                {
                    resolvedIds.Add(rawFitId);
                }
                else
                {
                    resolvedIds.Add(InvalidFieldId);
                }
            }

            resolvedSlotsPerScreen.Add((screen, template, resolvedIds));
        }

        if (unmappedFieldNames.Count > 0)
        {
            throw new InvalidOperationException(
                $"Cannot export .fit because these fields do not have verified Garmin FIT IDs yet: {string.Join(", ", unmappedFieldNames)}. Replace or clear them before exporting.");
        }

        // Clone raw messages so the loaded FitDocument stays immutable.
        var updatedMessages = new List<Mesg>(originalDoc.RawMessages.Count);
        var screenMesgsBySlot = new Dictionary<ushort, Mesg>();
        var unusedScreenSlots = new Queue<ushort>();
        var usedDataScreenTypes = new HashSet<byte>();

        foreach (var origMesg in originalDoc.RawMessages)
        {
            if (origMesg.Num == MesgNum.Sport)
            {
                var sportMesg = new SportMesg(origMesg);
                sportMesg.SetName(trimmedName);
                updatedMessages.Add(sportMesg);
                continue;
            }

            var cloned = new Mesg(origMesg);
            updatedMessages.Add(cloned);

            if (cloned.Num == ScreenMesgNum)
            {
                var slotIdx = TryReadUInt16(cloned, 254);
                if (slotIdx.HasValue)
                {
                    screenMesgsBySlot[slotIdx.Value] = cloned;
                    var enabled = TryReadByte(cloned, 1) ?? UnusedValue;
                    if (enabled == UnusedValue)
                    {
                        unusedScreenSlots.Enqueue(slotIdx.Value);
                    }
                    else
                    {
                        var st = TryReadByte(cloned, 10);
                        if (st.HasValue && st.Value < 20)
                        {
                            usedDataScreenTypes.Add(st.Value);
                        }
                    }
                }
            }
        }

        // Disable previously-enabled slots that were removed in the editor.
        var activeSlotIndices = screens
            .Where(s => s.FitSlotIndex.HasValue)
            .Select(s => s.FitSlotIndex!.Value)
            .ToHashSet();

        foreach (var (slotIdx, mesg) in screenMesgsBySlot)
        {
            var wasEnabled = (TryReadByte(mesg, 1) ?? UnusedValue) == EnabledValue;
            if (wasEnabled && !activeSlotIndices.Contains(slotIdx))
            {
                SetScalarFieldValue(mesg, 1, DisabledValue);
                SetScalarFieldValue(mesg, 9, UnusedValue);
            }
        }

        // Keep a populated global=14 message as a field-schema reference when activating unused slots
        // (Garmin.FIT.Sdk omits fields whose decoded wire values were all invalid/0xFF).
        var schemaTemplateMesg = screenMesgsBySlot.Values
            .FirstOrDefault(m => (TryReadByte(m, 1) ?? UnusedValue) != UnusedValue);

        // Patch active screens in display order.
        byte nextOrder = 0;
        byte nextDataType = 0;
        while (usedDataScreenTypes.Contains(nextDataType) && nextDataType < 19)
        {
            nextDataType++;
        }

        foreach (var (screen, template, resolvedIds) in resolvedSlotsPerScreen)
        {
            Mesg targetMesg;
            bool isNewSlot = false;

            if (screen.FitSlotIndex.HasValue && screenMesgsBySlot.TryGetValue(screen.FitSlotIndex.Value, out var existing))
            {
                targetMesg = existing;
            }
            else
            {
                if (unusedScreenSlots.Count == 0)
                {
                    throw new InvalidOperationException("No unused screen slots (global=14) remain in this FIT profile to add a new screen.");
                }

                var claimedSlot = unusedScreenSlots.Dequeue();
                targetMesg = screenMesgsBySlot[claimedSlot];
                isNewSlot = true;
            }

            var isSpecial = (screen.FitScreenType ?? 0) >= 20;
            var activeCount = (byte)Math.Clamp(resolvedIds.Count, 0, 10);
            var orderValue = screen.IsContextualFitScreen ? UnusedValue : nextOrder++;

            SetScalarFieldValue(targetMesg, 1, EnabledValue, schemaTemplateMesg, Fit.Enum);
            SetScalarFieldValue(targetMesg, 3, activeCount, schemaTemplateMesg, Fit.UInt8);
            SetScalarFieldValue(targetMesg, 9, orderValue, schemaTemplateMesg, Fit.UInt8);

            if (!isSpecial)
            {
                SetScalarFieldValue(targetMesg, 8, (byte)Math.Clamp(template.FitLayoutCode, 0, 255), schemaTemplateMesg, Fit.Enum);
            }

            if (isNewSlot)
            {
                SetScalarFieldValue(targetMesg, 10, nextDataType, schemaTemplateMesg, Fit.Enum);
                usedDataScreenTypes.Add(nextDataType);
                while (usedDataScreenTypes.Contains(nextDataType) && nextDataType < 19)
                {
                    nextDataType++;
                }

                SetScalarFieldValue(targetMesg, 11, (byte)1, schemaTemplateMesg, Fit.Enum);
                SetScalarFieldValue(targetMesg, 12, (byte)0, schemaTemplateMesg, Fit.Enum);

                var f4 = EnsureField(targetMesg, 4, schemaTemplateMesg);
                if (f4 is not null)
                {
                    for (int i = 0; i < 10; i++)
                    {
                        f4.SetValue(i, (object)(byte)(i + 1));
                    }
                }
            }

            var f7 = EnsureField(targetMesg, 7, schemaTemplateMesg);
            if (f7 is not null)
            {
                for (var i = 0; i < activeCount; i++)
                {
                    f7.SetValue(i, (object)resolvedIds[i]);
                }

                if (isNewSlot)
                {
                    for (var i = activeCount; i < 10; i++)
                    {
                        f7.SetValue(i, (object)InvalidFieldId);
                    }
                }
            }

            // Preserve empty f6 unless the user gave a real custom name (not an auto-generated placeholder).
            if (!IsAutoGeneratedScreenName(screen.Name))
            {
                var existingName = TryReadString(targetMesg, 6);
                if (!string.Equals(existingName, screen.Name.Trim(), StringComparison.Ordinal))
                {
                    var f6 = EnsureField(targetMesg, 6, schemaTemplateMesg);
                    f6?.SetValue(0, Encoding.UTF8.GetBytes(screen.Name.Trim() + "\0"));
                }
            }
        }

        var outputBytes = FitRoundTripper.Encode(updatedMessages);
        var before = FitInspector.Inspect(originalDoc);
        var after = FitInspector.Inspect(outputBytes);
        if (!after.IsFit || !after.IntegrityOk || !after.HasFileId)
        {
            throw new InvalidOperationException("Exported FIT file failed post-encode integrity verification.");
        }

        var diff = FitDiff.Compare(before, after);
        var suggestedFileName = FitProfileCloner.BuildSafeFileName(trimmedName, baseFileName);

        return new FitScreenExportResult(
            Bytes: outputBytes,
            SuggestedFileName: suggestedFileName,
            ProfileName: trimmedName,
            IntegrityOk: after.IntegrityOk,
            HasFileId: after.HasFileId,
            Diff: diff);
    }

    public static ushort? PeekProductId(byte[] sourceBytes)
    {
        ArgumentNullException.ThrowIfNull(sourceBytes);
        var doc = FitInspector.DecodeDocument(sourceBytes);
        if (!doc.IsFit) return null;
        foreach (var mesg in doc.RawMessages)
        {
            if (mesg.Num == MesgNum.FileId)
            {
                return TryReadUInt16(mesg, 2);
            }
        }
        return null;
    }

    public static string? InferDeviceId(ushort? productId) => productId switch
    {
        // Edge x30
        3122 or 3350 => "edge830",
        3121 or 3349 => "edge530",
        3570 or 3812 => "edge1030plus",
        2713 or 2924 => "edge1030",
        3095 => "edge1030bontrager",
        // Edge x40
        4062 => "edge840",
        4061 => "edge540",
        3843 or 4305 => "edge1040",
        // Edge x50 / x60
        4440 => "edge1050",
        4962 => "edge1060",
        4634 => "edge850",
        4633 => "edge550",
        // Legacy & Compact
        3112 or 3142 => "edge520plus",
        2530 or 2531 or 2599 or 2600 or 2628 or 2629 or 2630 => "edge820",
        1836 or 2052 or 2053 or 2070 or 2100 or 2204 or 2274 => "edge_1000",
        2067 or 2260 or 2261 => "edge_520",
        3558 or 3813 => "edge130plus",
        2909 or 3092 => "edge130",
        _ => null
    };

    public static string? InferGeneration(ushort? productId) => InferDeviceId(productId) switch
    {
        "edge830" or "edge530" or "edge1030plus" or "edge1030" or "edge1030bontrager"
            or "edge520plus" or "edge820" or "edge_1000" or "edge_520" or "edge130plus" or "edge130" => "x30",
        "edge840" or "edge540" or "edge1040" => "x40",
        "edge1050" or "edge1060" or "edge850" or "edge550" => "x50",
        _ => null
    };

    private static ScreenTemplateDefinition ResolveTemplate(
        IReadOnlyList<ScreenTemplateDefinition> templates,
        int fieldCount,
        byte layoutVariant,
        bool isSpecial)
    {
        if (isSpecial)
        {
            if (fieldCount == 0)
            {
                return templates.FirstOrDefault(t => t.TemplateId.Equals("special-screen", StringComparison.OrdinalIgnoreCase))
                    ?? templates.FirstOrDefault(t => t.Category.Equals("special", StringComparison.OrdinalIgnoreCase) && t.FitFieldCount == 0)
                    ?? templates[0];
            }

            var exactSpecial = templates.FirstOrDefault(t =>
                t.Category.Equals("special", StringComparison.OrdinalIgnoreCase) &&
                t.FitFieldCount == fieldCount);
            if (exactSpecial is not null)
            {
                return exactSpecial;
            }
        }

        var exactData = templates.FirstOrDefault(t =>
            t.Category.Equals("data", StringComparison.OrdinalIgnoreCase) &&
            t.FitFieldCount == fieldCount &&
            t.FitLayoutCode == layoutVariant);
        if (exactData is not null)
        {
            return exactData;
        }

        var countMatch = templates.FirstOrDefault(t =>
            t.Category.Equals("data", StringComparison.OrdinalIgnoreCase) &&
            t.FitFieldCount == fieldCount);
        if (countMatch is not null)
        {
            return countMatch;
        }

        return templates[0];
    }

    private static readonly Dictionary<byte, string> KnownSpecialScreenNames = new()
    {
        [25] = "Map",
        [44] = "Elevation",
        [57] = "GroupTrack List",
        [74] = "Lap Summary",
        [104] = "ClimbPro"
    };

    public static string? GetSpecialScreenName(byte screenType) =>
        KnownSpecialScreenNames.TryGetValue(screenType, out var name) ? name : null;

    public static string GetDisplayMessageName(ushort globalMesgNum, string fallbackName)
    {
        if (globalMesgNum == ScreenMesgNum &&
            (string.IsNullOrWhiteSpace(fallbackName) ||
             fallbackName.StartsWith("unknown", StringComparison.OrdinalIgnoreCase)))
        {
            return "screen_config";
        }

        return fallbackName;
    }

    public static string GetDisplayFieldName(ushort globalMesgNum, byte fieldNum, string fallbackName)
    {
        if (globalMesgNum == ScreenMesgNum &&
            (string.IsNullOrWhiteSpace(fallbackName) ||
             fallbackName.StartsWith("unknown", StringComparison.OrdinalIgnoreCase)))
        {
            return fieldNum switch
            {
                1 => "enabled",
                3 => "field_count",
                6 => "screen_name",
                7 => "data_fields",
                8 => "layout_variant",
                9 => "display_order",
                10 => "screen_type",
                254 => "slot_index",
                _ => fallbackName
            };
        }

        return fallbackName;
    }

    public static string FormatAnnotatedFieldValue(
        ushort globalMesgNum,
        byte fieldNum,
        string? rawValue,
        IReadOnlyDictionary<int, string> fitFieldNamesByFitId,
        IReadOnlyDictionary<string, string>? deviceDisplayNamesById = null)
    {
        if (rawValue is null)
        {
            return "—";
        }

        if (globalMesgNum == MesgNum.FileId && fieldNum == 2 &&
            ushort.TryParse(rawValue.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var prodId))
        {
            var devId = InferDeviceId(prodId);
            if (devId is not null)
            {
                var label = deviceDisplayNamesById is not null && deviceDisplayNamesById.TryGetValue(devId, out var display)
                    ? display
                    : devId;
                return $"{prodId} ({label})";
            }

            return rawValue;
        }

        if (globalMesgNum != ScreenMesgNum)
        {
            return rawValue;
        }

        if (fieldNum == 1 && byte.TryParse(rawValue.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var enabledVal))
        {
            return enabledVal switch
            {
                DisabledValue => "0 (Disabled)",
                EnabledValue => "1 (Enabled)",
                UnusedValue => "255 (Unused)",
                _ => rawValue
            };
        }

        if (fieldNum == 9 && byte.TryParse(rawValue.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var orderVal))
        {
            return orderVal == UnusedValue ? "255 (Auto)" : rawValue;
        }

        if (fieldNum == 10 && byte.TryParse(rawValue.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var screenTypeVal))
        {
            if (KnownSpecialScreenNames.TryGetValue(screenTypeVal, out var specialName))
            {
                return $"{screenTypeVal} ({specialName})";
            }

            if (screenTypeVal < 20)
            {
                return $"{screenTypeVal} (Data Screen {screenTypeVal + 1})";
            }

            return rawValue;
        }

        if (fieldNum == 7)
        {
            var trimmed = rawValue.Trim();
            var isArray = trimmed.StartsWith('[') && trimmed.EndsWith(']');
            var inner = isArray ? trimmed[1..^1] : trimmed;
            if (string.IsNullOrWhiteSpace(inner))
            {
                return rawValue;
            }

            var parts = inner.Split(',', StringSplitOptions.TrimEntries);
            var annotated = new List<string>(parts.Length);
            foreach (var part in parts)
            {
                if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fid))
                {
                    if (fid == InvalidFieldId)
                    {
                        annotated.Add("65535 (Empty)");
                    }
                    else if (fitFieldNamesByFitId.TryGetValue(fid, out var fieldName))
                    {
                        annotated.Add($"{fid} ({fieldName})");
                    }
                    else
                    {
                        annotated.Add($"{fid} (Unknown)");
                    }
                }
                else
                {
                    annotated.Add(part);
                }
            }

            var joined = string.Join(", ", annotated);
            return isArray ? $"[{joined}]" : joined;
        }

        return rawValue;
    }

    private static string GetDefaultSpecialScreenName(byte screenType, bool isAuto)
    {
        var baseName = KnownSpecialScreenNames.TryGetValue(screenType, out var known)
            ? known
            : $"Special #{screenType}";
        return isAuto ? $"{baseName} (Auto)" : baseName;
    }

    private static bool IsAutoGeneratedScreenName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            name.StartsWith("Data Screen ", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Special #", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var known in KnownSpecialScreenNames.Values)
        {
            if (name.Equals(known, StringComparison.OrdinalIgnoreCase) ||
                name.Equals($"{known} (Auto)", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static Field? EnsureField(Mesg mesg, byte fieldNum, Mesg? schemaTemplateMesg)
    {
        var existing = mesg.GetField(fieldNum);
        if (existing is not null)
        {
            return existing;
        }

        var templateField = schemaTemplateMesg?.GetField(fieldNum);
        if (templateField is null)
        {
            return null;
        }

        var created = new Field(templateField);
        mesg.SetField(created);
        return mesg.GetField(fieldNum) ?? created;
    }

    private static void SetScalarFieldValue(
        Mesg mesg,
        byte fieldNum,
        object value,
        Mesg? schemaTemplateMesg = null,
        byte fallbackFitType = Fit.Enum)
    {
        _ = fallbackFitType;
        var field = EnsureField(mesg, fieldNum, schemaTemplateMesg);
        field?.SetValue(0, value);
    }

    private static byte? TryReadByte(Mesg mesg, byte fieldNum)
    {
        var raw = mesg.GetFieldValue(fieldNum);
        if (raw is null) return null;
        try { return Convert.ToByte(raw, CultureInfo.InvariantCulture); }
        catch { return null; }
    }

    private static ushort? TryReadUInt16(Mesg mesg, byte fieldNum)
    {
        var raw = mesg.GetFieldValue(fieldNum);
        if (raw is null) return null;
        try { return Convert.ToUInt16(raw, CultureInfo.InvariantCulture); }
        catch { return null; }
    }

    private static string? TryReadString(Mesg mesg, byte fieldNum)
    {
        var raw = mesg.GetFieldValue(fieldNum);
        if (raw is null) return null;
        if (raw is byte[] bytes)
        {
            return Encoding.UTF8.GetString(bytes).TrimEnd('\0').Trim();
        }
        return raw.ToString()?.Trim();
    }

    private static List<ushort> ReadUInt16Array(Mesg mesg, byte fieldNum)
    {
        var result = new List<ushort>();
        var field = mesg.GetField(fieldNum);
        if (field is null) return result;

        var count = field.GetNumValues();
        for (var i = 0; i < count; i++)
        {
            var raw = field.GetValue(i);
            if (raw is null)
            {
                result.Add(InvalidFieldId);
                continue;
            }
            try
            {
                result.Add(Convert.ToUInt16(raw, CultureInfo.InvariantCulture));
            }
            catch
            {
                result.Add(InvalidFieldId);
            }
        }
        return result;
    }
}
