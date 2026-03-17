using Microsoft.Data.Sqlite;
using BrutalEngine.Core.Models;

namespace BrutalEngine.Core.Metadata;

/// <summary>
/// Encrypted SQLite database for image catalog, audit trail, and operator management.
/// Uses SQLite with password protection for air-gapped forensic compliance.
/// </summary>
public sealed class MetadataDb : IDisposable
{
    private readonly SqliteConnection _conn;

    public MetadataDb(string dbPath, string? password = null)
    {
        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
        };

        if (!string.IsNullOrEmpty(password))
            csb.Password = password;

        _conn = new SqliteConnection(csb.ConnectionString);
        _conn.Open();
        Initialize();
    }

    private void Initialize()
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS images (
                id TEXT PRIMARY KEY,
                source_path TEXT NOT NULL,
                sha256 TEXT NOT NULL,
                width INTEGER,
                height INTEGER,
                file_size INTEGER,
                imported_utc TEXT NOT NULL,
                incident_id TEXT,
                facility_code TEXT,
                equipment_tag TEXT,
                operator_notes TEXT
            );

            CREATE TABLE IF NOT EXISTS audit_log (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                operator_id TEXT NOT NULL,
                action TEXT NOT NULL,
                image_id TEXT NOT NULL,
                details TEXT,
                timestamp_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS operators (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                role TEXT NOT NULL,
                created_utc TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_audit_image ON audit_log(image_id);
            CREATE INDEX IF NOT EXISTS idx_audit_operator ON audit_log(operator_id);
            CREATE INDEX IF NOT EXISTS idx_images_incident ON images(incident_id);
            """;
        cmd.ExecuteNonQuery();
    }

    public void InsertImage(ForensicImage img)
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = """
            INSERT OR REPLACE INTO images (id, source_path, sha256, width, height, file_size,
                imported_utc, incident_id, facility_code, equipment_tag, operator_notes)
            VALUES ($id, $path, $sha, $w, $h, $size, $imported, $incident, $facility, $equip, $notes)
            """;
        cmd.Parameters.AddWithValue("$id", img.Id);
        cmd.Parameters.AddWithValue("$path", img.SourcePath);
        cmd.Parameters.AddWithValue("$sha", img.Sha256Hash);
        cmd.Parameters.AddWithValue("$w", img.WidthPx);
        cmd.Parameters.AddWithValue("$h", img.HeightPx);
        cmd.Parameters.AddWithValue("$size", img.FileSizeBytes);
        cmd.Parameters.AddWithValue("$imported", img.ImportedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$incident", (object?)img.Metadata.IncidentId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$facility", (object?)img.Metadata.FacilityCode ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$equip", (object?)img.Metadata.EquipmentTag ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$notes", (object?)img.Metadata.OperatorNotes ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public void LogAudit(AuditEntry entry)
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO audit_log (operator_id, action, image_id, details, timestamp_utc)
            VALUES ($op, $action, $img, $details, $ts)
            """;
        cmd.Parameters.AddWithValue("$op", entry.OperatorId);
        cmd.Parameters.AddWithValue("$action", entry.Action);
        cmd.Parameters.AddWithValue("$img", entry.ImageId);
        cmd.Parameters.AddWithValue("$details", (object?)entry.Details ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$ts", entry.TimestampUtc.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public List<AuditEntry> GetAuditLog(string? imageId = null, int limit = 100)
    {
        using var cmd = _conn.CreateCommand();
        if (imageId != null)
        {
            cmd.CommandText = "SELECT * FROM audit_log WHERE image_id = $img ORDER BY timestamp_utc DESC LIMIT $limit";
            cmd.Parameters.AddWithValue("$img", imageId);
        }
        else
        {
            cmd.CommandText = "SELECT * FROM audit_log ORDER BY timestamp_utc DESC LIMIT $limit";
        }
        cmd.Parameters.AddWithValue("$limit", limit);

        var entries = new List<AuditEntry>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            entries.Add(new AuditEntry
            {
                Id = reader.GetInt64(0),
                OperatorId = reader.GetString(1),
                Action = reader.GetString(2),
                ImageId = reader.GetString(3),
                Details = reader.IsDBNull(4) ? null : reader.GetString(4),
                TimestampUtc = DateTime.Parse(reader.GetString(5)),
            });
        }
        return entries;
    }

    public void InsertOperator(Operator op)
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = """
            INSERT OR REPLACE INTO operators (id, name, role, created_utc)
            VALUES ($id, $name, $role, $created)
            """;
        cmd.Parameters.AddWithValue("$id", op.Id);
        cmd.Parameters.AddWithValue("$name", op.Name);
        cmd.Parameters.AddWithValue("$role", op.Role.ToString());
        cmd.Parameters.AddWithValue("$created", op.CreatedUtc.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public List<ForensicImage> SearchImages(string? incidentId = null, string? facilityCode = null)
    {
        using var cmd = _conn.CreateCommand();
        var clauses = new List<string>();
        if (incidentId != null)
        {
            clauses.Add("incident_id = $incident");
            cmd.Parameters.AddWithValue("$incident", incidentId);
        }
        if (facilityCode != null)
        {
            clauses.Add("facility_code = $facility");
            cmd.Parameters.AddWithValue("$facility", facilityCode);
        }

        var where = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : "";
        cmd.CommandText = $"SELECT * FROM images {where} ORDER BY imported_utc DESC";

        var images = new List<ForensicImage>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            images.Add(new ForensicImage
            {
                Id = reader.GetString(0),
                SourcePath = reader.GetString(1),
                Sha256Hash = reader.GetString(2),
                WidthPx = reader.GetInt32(3),
                HeightPx = reader.GetInt32(4),
                FileSizeBytes = reader.GetInt64(5),
                ImportedUtc = DateTime.Parse(reader.GetString(6)),
                Metadata = new ImageMetadata
                {
                    IncidentId = reader.IsDBNull(7) ? null : reader.GetString(7),
                    FacilityCode = reader.IsDBNull(8) ? null : reader.GetString(8),
                    EquipmentTag = reader.IsDBNull(9) ? null : reader.GetString(9),
                    OperatorNotes = reader.IsDBNull(10) ? null : reader.GetString(10),
                },
            });
        }
        return images;
    }

    public void Dispose()
    {
        _conn.Dispose();
    }
}
