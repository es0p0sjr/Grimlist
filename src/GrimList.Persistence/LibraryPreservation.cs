using GrimList.Core;
using GrimList.Platform;

namespace GrimList.Persistence;

/// <summary>Reads a complete committed snapshot without opening/migrating an ArmyStore.</summary>
public static class LibraryPreservation
{
    public static Dataset ReadActive(ISqliteConnection connection)
    {
        // Deferred read transaction also works on a genuinely read-only connection.
        // Keep it across all manifest/chunk reads, including legacy snapshots.
        connection.Run("BEGIN");
        try
        {
            var active = connection.Run("SELECT value FROM settings WHERE key='active_source'").SingleOrDefault()?[0]
                ?? throw new InvalidDataException("No active library to preserve.");
            var dataset = DatasetStorage.Read(connection, active)
                ?? throw new InvalidDataException("No complete library snapshot. Preserve the original database for legacy recovery.");
            var portable = ReferenceModel.ExportDataset(dataset);
            portable.Validate();
            connection.Run("COMMIT");
            return portable;
        }
        catch { connection.Run("ROLLBACK"); throw; }
    }
}
