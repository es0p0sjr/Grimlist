using System.Text.Json;
using GrimList.Core;

namespace GrimList.Application;

/// <summary>Source-pinned identity completion only; no rule, price or scope replacement.</summary>
public static class ReferenceIdentityRecovery
{
    private static readonly Lazy<Dataset> correction = new(() =>
    {
        using var resource = typeof(ReferenceIdentityRecovery).Assembly.GetManifestResourceStream(
            "GrimList.Application.Resources.reference-identity-11.json")
            ?? throw new InvalidDataException("Missing reference identity evidence.");
        return JsonSerializer.Deserialize<Dataset>(resource, DataJson.Options)
            ?? throw new InvalidDataException("Empty reference identity evidence.");
    });
    public static Dataset Apply(Dataset data)
    {
        if (data.Source.Edition != "11" || data.Game != "Warhammer 40,000" || data.ReferenceCards == null) return data;
        var target = correction.Value.ReferenceCards!.Single();
        var id = target.Details!.FactionId;
        if ((data.FactionContexts ?? []).Count(c => c.Faction == target.Faction && c.CatalogueId == id) != 1
            || (data.Detachments ?? []).Count(d => d.Faction == target.Faction && d.Name == target.Detachment
                && d.FactionId == id && target.Details.Detachments!.Any(t => t.Id == d.Id)) != 1) return data;
        var candidates = data.ReferenceCards.Where(c => c.Details?.Id == target.Details.Id).ToList();
        if (candidates.Count != 1) return data;
        var current = candidates[0];
        if (current.Details!.FactionId.Length > 0 || current.Details.Edition != target.Details.Edition
            || current.Details.SourceId != target.Details.SourceId || current.Details.Scope != target.Details.Scope
            || current.Source?.ContentHash != target.Source!.ContentHash || current.Source.Edition != target.Source.Edition
            || ReferenceModel.ContentHash(current) != ReferenceModel.ContentHash(target)) return data;
        return data with { ReferenceCards = data.ReferenceCards.Select(c => ReferenceEquals(c, current)
            ? c with { Details = c.Details! with { FactionId = id } } : c).ToList() };
    }
}
