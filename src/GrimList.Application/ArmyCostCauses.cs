using GrimList.Core;

namespace GrimList.Application;

/// <summary>Names the units, enhancements and detachments whose cost changed for one army. Calculates no price itself.</summary>
internal static class ArmyCostCauses
{
    /// <summary>A total is the sum of its entries, so a changed total always has at least one line here.</summary>
    internal static List<string> Find(ArmyList army, Dataset? current, Dataset finished, ArmyResult before, ArmyResult after)
    {
        List<(string Name, string Change)> entries = [];
        foreach (var (old, next) in before.Entries.Zip(after.Entries))
        {
            var name = $"{old.Entry.Name} ({old.Entry.Models} model{(old.Entry.Models == 1 ? "" : "s")})";
            var listed = entries.Count;
            int? oldUnit = UnitPoints(old), newUnit = UnitPoints(next);
            if (oldUnit != null && newUnit != null && oldUnit != newUnit)
            {
                var oldAdditions = Additions(army, old.Entry, current); var newAdditions = Additions(army, old.Entry, finished);
                foreach (var key in oldAdditions.Keys.Union(newAdditions.Keys))
                {
                    var was = oldAdditions.GetValueOrDefault(key); var now = newAdditions.GetValueOrDefault(key);
                    if (was.Points != now.Points) entries.Add(($"Detachment {now.Name ?? was.Name}, for {name}", $"+{was.Points} → +{now.Points} pts"));
                }
                oldUnit -= oldAdditions.Values.Sum(a => a.Points); newUnit -= newAdditions.Values.Sum(a => a.Points);
            }
            if (oldUnit != newUnit) entries.Add((name, Change(oldUnit, newUnit)));
            if (old.EnhancementPoints != next.EnhancementPoints)
                entries.Add(($"{(old.Entry.Enhancement is { } chosen ? Enhancements.ShownName(army, finished, chosen) : "Enhancement")} on {old.Entry.Name}", Change(old.EnhancementPoints, next.EnhancementPoints)));
            if (listed == entries.Count && old.Points != next.Points) entries.Add((name, Change(old.Points, next.Points)));
        }
        var causes = entries.GroupBy(e => e).Select(g => g.Count() == 1 ? $"{g.Key.Name}: {g.Key.Change}" : $"{g.Count()} × {g.Key.Name}: {g.Key.Change} each").ToList();
        // Detachment points are a separate budget: they can change the validation, not the total.
        foreach (var name in DetachmentRules.Selected(army))
        {
            string was = DetachmentCost(army, name, current), now = DetachmentCost(army, name, finished);
            if (was != now) causes.Add($"Detachment {name}: {was} → {now}");
        }
        return causes;
    }

    private static int? UnitPoints(PricedEntry entry) => entry.BasePoints + entry.CopyTax + entry.WargearPoints;

    private static Dictionary<string, (string? Name, int Points)> Additions(ArmyList army, ArmyEntry entry, Dataset? data) =>
        (data?.FindUnit(entry.UnitKey)?.DetachmentCosts ?? []).Where(c => DetachmentRules.Contains(army, c.Detachment, data))
            .GroupBy(c => UnitIdentity.Normalize(c.Detachment)).ToDictionary(g => g.Key, g => ((string?)g.First().Detachment, g.Sum(c => c.Points)));

    private static string Change(int? before, int? after) => after == null ? $"{before} pts → unavailable" : $"{before?.ToString() ?? "unavailable"} → {after} pts";

    private static string DetachmentCost(ArmyList army, string name, Dataset? data)
    {
        var definition = DetachmentRules.Find(army, name, data);
        return DetachmentRules.Cost(definition) is { } cost ? $"{cost} DP" : string.IsNullOrWhiteSpace(definition?.Cost) ? "unavailable" : definition.Cost.Trim();
    }
}
