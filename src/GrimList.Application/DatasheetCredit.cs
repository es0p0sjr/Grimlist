using System.Text.Json;
using GrimList.Core;
using GrimList.Platform;

namespace GrimList.Application;

/// <summary>The credit that must be visible wherever 40kdc-data datasheets are used, and only there.</summary>
public static class DatasheetCredit
{
    public const string Text = "Powered by 40kdc-data", Url = "https://40kdc.alpacasoft.dev";
    public const string OpenFailed = "Could not open the browser. Source: " + Url;
    private const string CheckName = "datasheet-credit", Used = "used", Unused = "unused";

    public static bool Needed(Dataset? data) => data?.Units.Any(u => u.StatsSource?.Name == DatasheetUpdate.SourceName) == true;

    /// <summary>
    /// Whether the installed library needs the credit. Can read the complete library, so call it off the UI thread;
    /// the answer is stored for the library revision.
    /// </summary>
    public static bool Installed(IArmyRepository repository)
    {
        var revision = repository.LibraryRevision();
        if (repository.HasLibraryCheck(CheckName, Used, revision)) return true;
        if (repository.HasLibraryCheck(CheckName, Unused, revision)) return false;
        LoadedLibrary loaded;
        // A damaged library must not close Manage data, where it can be replaced.
        try { loaded = repository.LoadLibrary(); }
        catch (Exception error) when (error is InvalidDataException or JsonException or IOException) { return false; }
        Record(repository, loaded);
        return Needed(loaded.Dataset);
    }

    internal static void Record(IArmyRepository repository, LoadedLibrary loaded)
        => repository.RecordLibraryCheck(CheckName, Needed(loaded.Dataset) ? Used : Unused, loaded.Revision);
}
