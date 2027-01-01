namespace EdgeProfileEditor.Core;

public static class FitDiff
{
    public static FitDiffResult Compare(byte[] beforeBytes, byte[] afterBytes)
    {
        var before = FitInspector.Inspect(beforeBytes);
        var after = FitInspector.Inspect(afterBytes);
        return Compare(before, after);
    }

    public static FitDiffResult Compare(FitInspectionResult before, FitInspectionResult after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        var maxCount = Math.Max(before.Messages.Count, after.Messages.Count);
        var messageDiffs = new List<FitMessageDiff>(maxCount);
        var added = 0;
        var removed = 0;
        var modified = 0;
        var unchanged = 0;

        for (var i = 0; i < maxCount; i++)
        {
            var hasBefore = i < before.Messages.Count;
            var hasAfter = i < after.Messages.Count;

            if (hasBefore && !hasAfter)
            {
                var b = before.Messages[i];
                removed++;
                messageDiffs.Add(new FitMessageDiff(
                    Index: i,
                    GlobalMesgNum: b.GlobalMesgNum,
                    Name: b.Name,
                    Status: FitDiffStatus.Removed,
                    FieldDiffs: b.Fields.Select(f => new FitFieldDiff(
                        f.FieldNum, f.Name, f.IsDeveloperField, FitDiffStatus.Removed, f.DisplayValue, null)).ToList()));
                continue;
            }

            if (!hasBefore && hasAfter)
            {
                var a = after.Messages[i];
                added++;
                messageDiffs.Add(new FitMessageDiff(
                    Index: i,
                    GlobalMesgNum: a.GlobalMesgNum,
                    Name: a.Name,
                    Status: FitDiffStatus.Added,
                    FieldDiffs: a.Fields.Select(f => new FitFieldDiff(
                        f.FieldNum, f.Name, f.IsDeveloperField, FitDiffStatus.Added, null, f.DisplayValue)).ToList()));
                continue;
            }

            var beforeMsg = before.Messages[i];
            var afterMsg = after.Messages[i];

            if (beforeMsg.GlobalMesgNum != afterMsg.GlobalMesgNum)
            {
                modified++;
                var fieldDiffs = new List<FitFieldDiff>
                {
                    new(
                        FieldNum: 255,
                        Name: "<global_mesg_num>",
                        IsDeveloperField: false,
                        Status: FitDiffStatus.Modified,
                        BeforeValue: $"{beforeMsg.GlobalMesgNum} ({beforeMsg.Name})",
                        AfterValue: $"{afterMsg.GlobalMesgNum} ({afterMsg.Name})")
                };
                messageDiffs.Add(new FitMessageDiff(
                    Index: i,
                    GlobalMesgNum: afterMsg.GlobalMesgNum,
                    Name: $"{beforeMsg.Name} → {afterMsg.Name}",
                    Status: FitDiffStatus.Modified,
                    FieldDiffs: fieldDiffs));
                continue;
            }

            var msgFieldDiffs = CompareFields(beforeMsg.Fields, afterMsg.Fields);
            var hasFieldChange = msgFieldDiffs.Any(f => f.Status != FitDiffStatus.Unchanged);
            if (hasFieldChange)
            {
                modified++;
            }
            else
            {
                unchanged++;
            }

            messageDiffs.Add(new FitMessageDiff(
                Index: i,
                GlobalMesgNum: beforeMsg.GlobalMesgNum,
                Name: beforeMsg.Name,
                Status: hasFieldChange ? FitDiffStatus.Modified : FitDiffStatus.Unchanged,
                FieldDiffs: msgFieldDiffs));
        }

        return new FitDiffResult(
            BeforeMessageCount: before.Messages.Count,
            AfterMessageCount: after.Messages.Count,
            AddedMessages: added,
            RemovedMessages: removed,
            ModifiedMessages: modified,
            UnchangedMessages: unchanged,
            MessageDiffs: messageDiffs);
    }

    private static List<FitFieldDiff> CompareFields(
        IReadOnlyList<FitFieldDto> beforeFields,
        IReadOnlyList<FitFieldDto> afterFields)
    {
        var beforeMap = beforeFields
            .GroupBy(f => (f.IsDeveloperField, f.DeveloperDataIndex, f.FieldNum))
            .ToDictionary(g => g.Key, g => g.First());

        var afterMap = afterFields
            .GroupBy(f => (f.IsDeveloperField, f.DeveloperDataIndex, f.FieldNum))
            .ToDictionary(g => g.Key, g => g.First());

        var allKeys = beforeMap.Keys
            .Union(afterMap.Keys)
            .OrderBy(k => k.IsDeveloperField)
            .ThenBy(k => k.DeveloperDataIndex ?? 0)
            .ThenBy(k => k.FieldNum);

        var diffs = new List<FitFieldDiff>();
        foreach (var key in allKeys)
        {
            var hasBefore = beforeMap.TryGetValue(key, out var bf);
            var hasAfter = afterMap.TryGetValue(key, out var af);

            if (hasBefore && !hasAfter)
            {
                diffs.Add(new FitFieldDiff(bf!.FieldNum, bf.Name, bf.IsDeveloperField, FitDiffStatus.Removed, bf.DisplayValue, null));
            }
            else if (!hasBefore && hasAfter)
            {
                diffs.Add(new FitFieldDiff(af!.FieldNum, af.Name, af.IsDeveloperField, FitDiffStatus.Added, null, af.DisplayValue));
            }
            else if (bf!.DisplayValue != af!.DisplayValue)
            {
                diffs.Add(new FitFieldDiff(bf.FieldNum, bf.Name, bf.IsDeveloperField, FitDiffStatus.Modified, bf.DisplayValue, af.DisplayValue));
            }
            else
            {
                diffs.Add(new FitFieldDiff(bf.FieldNum, bf.Name, bf.IsDeveloperField, FitDiffStatus.Unchanged, bf.DisplayValue, af.DisplayValue));
            }
        }

        return diffs;
    }
}
