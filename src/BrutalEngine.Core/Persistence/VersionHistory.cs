// ▮ BRUTAL ENGINE — Version History & Autosave (SQLite-backed)
// Copyright (c) 2026 IGNACIO. MIT License.

using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace BrutalEngine.Core.Persistence;

/// <summary>
/// A saved version entry in the local version history.
/// </summary>
public sealed class VersionEntry
{
    public long Id { get; set; }
    public string ProjectId { get; set; } = "";
    public string Label { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public long DataSize { get; set; }
    public string Hash { get; set; } = "";
}

/// <summary>
/// Local version history and autosave engine backed by SQLite.
/// Stores compressed project state snapshots for offline rollback.
/// </summary>
public sealed class VersionHistory : IDisposable
{
    private readonly SqliteConnection _db;
    private readonly string _autosaveDir;
    private System.Timers.Timer? _autosaveTimer;
    private Func<byte[]>? _stateProvider;

    public event Action<string>? AutosaveCompleted;
    public event Action<string>? AutosaveFailed;

    public VersionHistory(string dbPath, string autosaveDir)
    {
        _autosaveDir = autosaveDir;
        Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
        Directory.CreateDirectory(autosaveDir);

        _db = new SqliteConnection($"Data Source={dbPath}");
        _db.Open();
        InitSchema();
    }

    private void InitSchema()
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS versions (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                project_id TEXT NOT NULL,
                label TEXT NOT NULL,
                timestamp TEXT NOT NULL,
                data_size INTEGER NOT NULL,
                hash TEXT NOT NULL,
                data BLOB NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_versions_project ON versions(project_id);
            CREATE TABLE IF NOT EXISTS autosaves (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                project_id TEXT NOT NULL,
                timestamp TEXT NOT NULL,
                file_path TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Save a new version snapshot (compressed).
    /// </summary>
    public long SaveVersion(string projectId, string label, byte[] stateData)
    {
        var compressed = Compress(stateData);
        var hash = ComputeHash(stateData);

        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO versions (project_id, label, timestamp, data_size, hash, data)
            VALUES (@pid, @label, @ts, @size, @hash, @data);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("@pid", projectId);
        cmd.Parameters.AddWithValue("@label", label);
        cmd.Parameters.AddWithValue("@ts", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("@size", stateData.Length);
        cmd.Parameters.AddWithValue("@hash", hash);
        cmd.Parameters.AddWithValue("@data", compressed);

        return (long)cmd.ExecuteScalar()!;
    }

    /// <summary>
    /// List all versions for a project.
    /// </summary>
    public List<VersionEntry> GetVersions(string projectId)
    {
        var results = new List<VersionEntry>();
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "SELECT id, project_id, label, timestamp, data_size, hash FROM versions WHERE project_id = @pid ORDER BY id DESC";
        cmd.Parameters.AddWithValue("@pid", projectId);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new VersionEntry
            {
                Id = reader.GetInt64(0),
                ProjectId = reader.GetString(1),
                Label = reader.GetString(2),
                Timestamp = DateTime.Parse(reader.GetString(3)),
                DataSize = reader.GetInt64(4),
                Hash = reader.GetString(5),
            });
        }
        return results;
    }

    /// <summary>
    /// Restore a specific version (returns decompressed state data).
    /// </summary>
    public byte[]? RestoreVersion(long versionId)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "SELECT data FROM versions WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", versionId);

        var result = cmd.ExecuteScalar();
        if (result is byte[] compressed)
            return Decompress(compressed);
        return null;
    }

    /// <summary>
    /// Delete a specific version.
    /// </summary>
    public void DeleteVersion(long versionId)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "DELETE FROM versions WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", versionId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Start periodic autosave.
    /// </summary>
    public void StartAutosave(string projectId, Func<byte[]> stateProvider, int intervalSeconds = 60)
    {
        _stateProvider = stateProvider;
        _autosaveTimer?.Stop();
        _autosaveTimer = new System.Timers.Timer(intervalSeconds * 1000);
        _autosaveTimer.Elapsed += (_, _) => PerformAutosave(projectId);
        _autosaveTimer.AutoReset = true;
        _autosaveTimer.Start();
    }

    public void StopAutosave()
    {
        _autosaveTimer?.Stop();
        _autosaveTimer?.Dispose();
        _autosaveTimer = null;
    }

    private void PerformAutosave(string projectId)
    {
        try
        {
            var data = _stateProvider?.Invoke();
            if (data is null || data.Length == 0) return;

            var fileName = $"autosave_{projectId}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.brutal";
            var filePath = Path.Combine(_autosaveDir, fileName);

            File.WriteAllBytes(filePath, Compress(data));

            // Log in DB
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "INSERT INTO autosaves (project_id, timestamp, file_path) VALUES (@pid, @ts, @fp)";
            cmd.Parameters.AddWithValue("@pid", projectId);
            cmd.Parameters.AddWithValue("@ts", DateTime.UtcNow.ToString("O"));
            cmd.Parameters.AddWithValue("@fp", filePath);
            cmd.ExecuteNonQuery();

            // Keep only last 20 autosaves
            CleanupAutosaves(projectId, 20);

            AutosaveCompleted?.Invoke(filePath);
        }
        catch (Exception ex)
        {
            AutosaveFailed?.Invoke(ex.Message);
        }
    }

    /// <summary>
    /// Recover from the latest autosave.
    /// </summary>
    public byte[]? RecoverLatestAutosave(string projectId)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "SELECT file_path FROM autosaves WHERE project_id = @pid ORDER BY id DESC LIMIT 1";
        cmd.Parameters.AddWithValue("@pid", projectId);

        var path = cmd.ExecuteScalar() as string;
        if (path is null || !File.Exists(path)) return null;

        return Decompress(File.ReadAllBytes(path));
    }

    private void CleanupAutosaves(string projectId, int keepCount)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
            SELECT id, file_path FROM autosaves WHERE project_id = @pid
            ORDER BY id DESC LIMIT -1 OFFSET @keep
            """;
        cmd.Parameters.AddWithValue("@pid", projectId);
        cmd.Parameters.AddWithValue("@keep", keepCount);

        var toDelete = new List<(long id, string path)>();
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
                toDelete.Add((reader.GetInt64(0), reader.GetString(1)));
        }

        foreach (var (id, path) in toDelete)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
            using var delCmd = _db.CreateCommand();
            delCmd.CommandText = "DELETE FROM autosaves WHERE id = @id";
            delCmd.Parameters.AddWithValue("@id", id);
            delCmd.ExecuteNonQuery();
        }
    }

    private static byte[] Compress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var gz = new GZipStream(output, CompressionLevel.Optimal))
            gz.Write(data, 0, data.Length);
        return output.ToArray();
    }

    private static byte[] Decompress(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var gz = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gz.CopyTo(output);
        return output.ToArray();
    }

    private static string ComputeHash(byte[] data)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = sha.ComputeHash(data);
        return Convert.ToHexString(hash)[..16];
    }

    public void Dispose()
    {
        StopAutosave();
        _db.Dispose();
    }
}
