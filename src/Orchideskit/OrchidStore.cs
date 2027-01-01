using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    private readonly string _database;
    private readonly string _files;

    public OrchidStore(string databasePath)
    {
        _database = CollectionFiles.External(databasePath);
        _files = _database + ".files";
        CollectionFiles.CheckPath(_files, directory: true);
        if (Directory.Exists(_files) && (!File.Exists(_database) || new FileInfo(_database).Length == 0))
            throw new IOException("Keep the photo files safe. The collection database is missing or empty.");

        using var connection = CollectionConnection(SqliteOpenMode.ReadWriteCreate);
        connection.Open();
        CollectionFiles.RequireFile(_database);
        Migrate(connection);
        ReconcilePhotoFiles(connection);
    }

    // Each operation opens the database again. A second name may have appeared since startup.
    private SqliteConnection CollectionConnection(SqliteOpenMode mode = SqliteOpenMode.ReadWrite)
    {
        CollectionFiles.CheckPath(_database);
        var options = new SqliteConnectionStringBuilder { DataSource = _database, Mode = mode, Pooling = false };
        return new SqliteConnection(options.ToString());
    }

    public Orchid Add(string? name)
    {
        var normalized = Orchid.NormalizeName(name);
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO orchids (name) VALUES ($name) RETURNING id;";
        command.Parameters.AddWithValue("$name", normalized);
        return new Orchid((long)command.ExecuteScalar()!, normalized);
    }

    public bool Rename(long id, string? name)
    {
        var normalized = Orchid.NormalizeName(name);
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET name = $name WHERE id = $id;";
        command.Parameters.AddWithValue("$name", normalized);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    internal Orchid? SaveProfile(Orchid draft)
    {
        var saved = draft with { Name = Orchid.NormalizeName(draft.Name), Seller = draft.Seller.Trim() };
        if (!Orchid.IsValidAcquisitionDate(saved.AcquisitionDate, DateOnly.FromDateTime(DateTime.Today)))
            throw new ArgumentException("Expected a valid acquisition date no later than today.", nameof(draft));

        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE orchids SET name = $name, classification = $classification, seller = $seller,
                purchase_price_cents = $cents, acquisition_date = $date, notes = $notes
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", saved.Id);
        command.Parameters.AddWithValue("$name", saved.Name);
        command.Parameters.AddWithValue("$classification", (int)saved.Classification);
        command.Parameters.AddWithValue("$seller", saved.Seller);
        var cents = saved.PurchasePriceCents;
        command.Parameters.AddWithValue("$cents", cents.HasValue ? cents.Value : DBNull.Value);
        command.Parameters.AddWithValue("$date", (object?)saved.AcquisitionDate ?? DBNull.Value);
        command.Parameters.AddWithValue("$notes", saved.Notes);
        return command.ExecuteNonQuery() == 1 ? saved : null;
    }

    public bool SaveNotes(long id, string notes)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET notes = $notes WHERE id = $id;";
        command.Parameters.AddWithValue("$notes", notes);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public string? SaveSeller(long id, string? seller)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET seller = $seller WHERE id = $id RETURNING seller;";
        command.Parameters.AddWithValue("$seller", seller?.Trim() ?? "");
        command.Parameters.AddWithValue("$id", id);
        return (string?)command.ExecuteScalar();
    }

    public bool SavePurchasePrice(long id, long? cents)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET purchase_price_cents = $cents WHERE id = $id;";
        command.Parameters.AddWithValue("$cents", cents.HasValue ? cents.Value : DBNull.Value);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public bool SaveAcquisitionDate(long id, string? date)
    {
        if (!Orchid.IsValidAcquisitionDate(date, DateOnly.FromDateTime(DateTime.Today)))
            throw new ArgumentException("Expected a valid acquisition date no later than today.", nameof(date));

        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET acquisition_date = $date WHERE id = $id;";
        command.Parameters.AddWithValue("$date", (object?)date ?? DBNull.Value);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public bool SaveClassification(long id, Classification classification)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET classification = $classification WHERE id = $id;";
        command.Parameters.AddWithValue("$classification", (int)classification);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public long? SaveEvent(long orchidId, HistoryEntry entry, params string[] childNames) =>
        SaveEventWithChildren(orchidId, entry, childNames).Id;

    internal long? SaveEventSession((long OrchidId, PhotoImport[] Photos)[] recipients, HistoryEntry entry)
    {
        if (recipients.Length == 0 || recipients.DistinctBy(plant => plant.OrchidId).Count() != recipients.Length)
            throw new ArgumentException("Choose one or more distinct orchids.", nameof(recipients));
        if (entry.EventId is not null)
            throw new ArgumentException("A session can only add new events.", nameof(entry));
        if (recipients.Any(plant => plant.Photos.Length > 0))
            return SaveEventPhotos(recipients, entry, [], session: true).Id;

        using var connection = CollectionConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        // A retry can have no photos left in the draft.
        ReconcileSessionImports(command);
        var saved = WriteSession(command, recipients, entry);
        if (saved is null)
            return null;
        transaction.Commit();
        return saved[recipients[0].OrchidId];
    }

    private static Dictionary<long, long>? WriteSession(SqliteCommand command,
        (long OrchidId, PhotoImport[] Photos)[] recipients, HistoryEntry entry)
    {
        // Prepare once so every recipient gets the same session ID and recording instant.
        var target = PrepareEvent(command, entry);
        var saved = new Dictionary<long, long>(recipients.Length);
        foreach (var orchidId in recipients.Select(plant => plant.OrchidId))
        {
            target.Value = orchidId;
            // INSERT ... SELECT returns no ID for a missing plant. Roll back the entire set.
            if (command.ExecuteScalar() is not long id)
                return null;
            saved.Add(orchidId, id);
        }
        return saved;
    }

    internal bool CorrectEvents(ActivityEntry[] targets, ActivityChanges changes)
    {
        if (targets.Length == 0 || targets.Any(t => t.Event.EventId is null) ||
            targets.DistinctBy(t => t.Event.EventId).Count() != targets.Length)
            throw new ArgumentException("Choose distinct saved events.", nameof(targets));
        if (changes.Fertilizer is not null && targets.Any(t => t.Event.Kind != "Fertilizing"))
            throw new ArgumentException("Only Fertilizing events share a fertilizer field.", nameof(changes));

        using var connection = CollectionConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        // The entire preview is stale if even one entry disappeared or changed.
        command.CommandText = """
            UPDATE events SET event_date = $date, note = $note, fertilizer = $fertilizer
            WHERE id = $event AND orchid_id = $orchid AND removed_at IS NULL AND kind = $kind
              AND event_date IS $oldDate AND note = $oldNote AND fertilizer = $oldFertilizer;
            """;
        var today = DateOnly.FromDateTime(DateTime.Today);
        foreach (var target in targets)
        {
            var original = target.Event;
            var proposed = changes.Apply(target).Event;
            if (!proposed.IsValid(today))
                throw new ArgumentException("Invalid event details or date.", nameof(changes));

            command.Parameters.Clear();
            command.Parameters.AddWithValue("$event", original.EventId!.Value);
            command.Parameters.AddWithValue("$orchid", target.OrchidId);
            command.Parameters.AddWithValue("$kind", original.Kind);
            command.Parameters.AddWithValue("$oldDate", (object?)original.Date ?? DBNull.Value);
            command.Parameters.AddWithValue("$oldNote", original.Note);
            command.Parameters.AddWithValue("$oldFertilizer", original.Fertilizer);
            command.Parameters.AddWithValue("$date", (object?)proposed.Date ?? DBNull.Value);
            command.Parameters.AddWithValue("$note", proposed.Note);
            command.Parameters.AddWithValue("$fertilizer", proposed.Fertilizer);
            if (command.ExecuteNonQuery() != 1)
                return false;
        }
        transaction.Commit();
        return true;
    }

    private static string[] DivisionNames(HistoryEntry entry, string[] childNames)
    {
        if (childNames.Length > 0 && entry.Kind != "Division")
            throw new ArgumentException("Only divisions can create child plants.", nameof(childNames));
        return childNames.Select(Orchid.NormalizeName).ToArray();
    }

    private static (long? Id, IReadOnlyList<Orchid> Children) WriteChildren(
        SqliteCommand command, long orchidId, HistoryEntry entry, string[] names, long savedId)
    {
        if (names.Length == 0)
            return (savedId, []);
        var children = new List<Orchid>(names.Length);
        command.Parameters.Clear();
        command.CommandText = "INSERT INTO orchids (name, division_id) VALUES ($name, $division) RETURNING id;";
        command.Parameters.AddWithValue("$division", savedId);
        var childName = command.Parameters.Add("$name", SqliteType.Text);
        foreach (var name in names)
        {
            childName.Value = name;
            if (command.ExecuteScalar() is not long id)
                return (null, []);
            children.Add(new Orchid(id, name, Origin: new DivisionOrigin(savedId, orchidId, entry.Date)));
        }
        return (savedId, children);
    }

    private static SqliteParameter PrepareEvent(SqliteCommand command, HistoryEntry entry)
    {
        if (!entry.IsValid(DateOnly.FromDateTime(DateTime.Today)))
            throw new ArgumentException("Invalid event details or date.", nameof(entry));

        if (entry.EventId is long eventId)
        {
            command.CommandText = """
                UPDATE events SET kind = $kind, event_date = $date, note = $note, fertilizer = $fertilizer
                WHERE id = $event AND orchid_id = $orchid AND removed_at IS NULL
                  AND ($kind = 'Division' OR NOT EXISTS (SELECT 1 FROM orchids WHERE division_id = $event))
                RETURNING id;
                """;
            command.Parameters.AddWithValue("$event", eventId);
        }
        else
        {
            command.CommandText = """
                INSERT INTO events (orchid_id, kind, event_date, note, fertilizer, recorded_at, session_id)
                SELECT id, $kind, $date, $note, $fertilizer, $recorded, $session FROM orchids WHERE id = $orchid
                RETURNING id;
                """;
            command.Parameters.AddWithValue("$recorded", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$session", Guid.NewGuid().ToString("N"));
        }
        command.Parameters.AddWithValue("$kind", entry.Kind);
        command.Parameters.AddWithValue("$date", (object?)entry.Date ?? DBNull.Value);
        command.Parameters.AddWithValue("$note", entry.Note);
        command.Parameters.AddWithValue("$fertilizer", entry.Fertilizer);
        return command.Parameters.Add("$orchid", SqliteType.Integer);
    }

    public IReadOnlyList<HistoryEntry> History(long orchidId)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, kind, event_date, note, fertilizer, id AS sequence, 0 AS restored
            FROM events WHERE orchid_id = $orchid AND removed_at IS NULL
            UNION ALL
            SELECT NULL, 'Archived: ' || reason, event_date, note, '', id, 0
            FROM archives WHERE orchid_id = $orchid
            UNION ALL
            SELECT NULL, 'Restored', restored_on, '', '', id, 1
            FROM archives WHERE orchid_id = $orchid AND restored_on IS NOT NULL
            ORDER BY event_date DESC, sequence DESC, restored DESC;
            """;
        command.Parameters.AddWithValue("$orchid", orchidId);
        using var reader = command.ExecuteReader();
        var entries = new List<HistoryEntry>();
        while (reader.Read())
            entries.Add(ReadEvent(reader));
        return entries;
    }

    private static HistoryEntry ReadEvent(SqliteDataReader reader) =>
        new(reader.IsDBNull(0) ? null : reader.GetInt64(0), reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetString(3), reader.GetString(4));

    public bool Archive(long id, string reason, string? date, string note)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (!ArchiveEntry.Reasons.Contains(reason))
            throw new ArgumentException("Choose an archive reason.", nameof(reason));
        if (!Orchid.IsValidEventDate(date, today))
            throw new ArgumentException("Expected a valid archive date no later than today.", nameof(date));

        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO archives (orchid_id, reason, event_date, note, recorded_on)
            SELECT id, $reason, $date, $note, $today FROM orchids WHERE id = $id
            ON CONFLICT(orchid_id) WHERE restored_on IS NULL DO NOTHING;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$reason", reason);
        command.Parameters.AddWithValue("$date", (object?)date ?? DBNull.Value);
        command.Parameters.AddWithValue("$note", note);
        command.Parameters.AddWithValue("$today", today);
        return command.ExecuteNonQuery() == 1;
    }

    public bool Restore(long id)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE archives SET restored_on = $today WHERE orchid_id = $id AND restored_on IS NULL;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$today", DateOnly.FromDateTime(DateTime.Today));
        return command.ExecuteNonQuery() == 1;
    }

    public IReadOnlyList<Orchid> List() => ListAll().Where(plant => plant.Archive is null).ToArray();

    public IReadOnlyList<Orchid> ListAll()
    {
        using var connection = CollectionConnection();
        connection.Open();
        return ListAll(connection, null);
    }

    private static List<Orchid> ListAll(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT orchids.id, name, notes, seller, purchase_price_cents, acquisition_date, classification,
                   archives.reason, archives.event_date, archives.note,
                   events.id, events.orchid_id, events.event_date
            FROM orchids LEFT JOIN archives ON orchids.id = archives.orchid_id AND restored_on IS NULL
            LEFT JOIN events ON events.id = orchids.division_id
            ORDER BY orchids.id DESC;
            """;
        using var reader = command.ExecuteReader();
        var orchids = new List<Orchid>();
        while (reader.Read())
            orchids.Add(ReadOrchid(reader));

        return orchids;
    }

    private static Orchid ReadOrchid(SqliteDataReader reader)
    {
        ArchiveEntry? archive = null;
        if (!reader.IsDBNull(7))
            archive = new ArchiveEntry(reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetString(8), reader.GetString(9));
        DivisionOrigin? origin = null;
        if (!reader.IsDBNull(10))
            origin = new DivisionOrigin(reader.GetInt64(10), reader.GetInt64(11), reader.IsDBNull(12) ? null : reader.GetString(12));
        return new Orchid(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetInt64(4),
            reader.IsDBNull(5) ? null : reader.GetString(5),
            (Classification)reader.GetInt32(6),
            archive,
            origin);
    }
}
