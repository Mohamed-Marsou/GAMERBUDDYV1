using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace GamerBuddy.Core;

/// <summary>Local SQLite database. All values go in as parameters.</summary>
public sealed class Store : IDisposable, ICache
{
    private readonly SqliteConnection _db;
    private readonly Lock _lock = new();
    public string Folder { get; }
    public string CoverFolder => Path.Combine(Folder, "covers");

    public Store(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(CoverFolder);
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, "gamerbuddy.db"), Pooling = false }.ToString());
        _db.Open();
        Run("PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;");
        Run("""
            CREATE TABLE IF NOT EXISTS setting(key TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS game(id INTEGER PRIMARY KEY, name TEXT NOT NULL, exe TEXT NOT NULL UNIQUE COLLATE NOCASE, cover TEXT, genre TEXT, developer TEXT, released TEXT, description TEXT, source TEXT, favorite INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS session(id INTEGER PRIMARY KEY, game_id INTEGER NOT NULL REFERENCES game(id) ON DELETE CASCADE, start TEXT NOT NULL, end TEXT NOT NULL, avg_fps REAL, low_fps REAL, max_gpu REAL, max_cpu REAL, max_ram REAL);
            CREATE TABLE IF NOT EXISTS sample(session_id INTEGER NOT NULL REFERENCES session(id) ON DELETE CASCADE, at TEXT NOT NULL, data TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS sample_session ON sample(session_id);
            CREATE TABLE IF NOT EXISTS alert(id INTEGER PRIMARY KEY, game_id INTEGER NOT NULL REFERENCES game(id) ON DELETE CASCADE, part INTEGER, level INTEGER, lim REAL, peak REAL, start TEXT, seconds REAL, state INTEGER, seen INTEGER);
            CREATE TABLE IF NOT EXISTS cache(key TEXT PRIMARY KEY, value TEXT NOT NULL);
            """);
        Migrate();
    }

    /// <summary>Upgrades older databases. PRAGMA user_version says how far this one has come.</summary>
    private void Migrate()
    {
        var version = Query("PRAGMA user_version", r => r.GetInt64(0)).First();
        if (version < 1)
        {
            Run("""
                ALTER TABLE game ADD COLUMN proc TEXT;
                ALTER TABLE session ADD COLUMN avg_gpu REAL;
                ALTER TABLE session ADD COLUMN p95_gpu REAL;
                ALTER TABLE session ADD COLUMN avg_cpu REAL;
                ALTER TABLE session ADD COLUMN p95_cpu REAL;
                ALTER TABLE session ADD COLUMN idle REAL NOT NULL DEFAULT 0;
                ALTER TABLE session ADD COLUMN throttle REAL NOT NULL DEFAULT 0;
                CREATE TABLE IF NOT EXISTS event(id INTEGER PRIMARY KEY, at TEXT NOT NULL, title TEXT NOT NULL, kind TEXT NOT NULL, game_id INTEGER REFERENCES game(id) ON DELETE CASCADE);
                CREATE TABLE IF NOT EXISTS marker(id INTEGER PRIMARY KEY, session_id INTEGER NOT NULL REFERENCES session(id) ON DELETE CASCADE, at TEXT NOT NULL, note TEXT NOT NULL);
                PRAGMA user_version=1;
                """);
        }
        if (version < 2)
        {
            Run("""
                CREATE TABLE IF NOT EXISTS idle_sample(at TEXT NOT NULL, data TEXT NOT NULL);
                CREATE INDEX IF NOT EXISTS idle_sample_at ON idle_sample(at);
                CREATE TABLE IF NOT EXISTS finding(id INTEGER PRIMARY KEY, at TEXT NOT NULL, kind TEXT NOT NULL, title TEXT NOT NULL, detail TEXT NOT NULL, process TEXT NOT NULL, state INTEGER NOT NULL DEFAULT 0);
                PRAGMA user_version=2;
                """);
        }
        if (version < 3)
        {
            Run("""
                ALTER TABLE game ADD COLUMN banner TEXT;
                ALTER TABLE game ADD COLUMN meta TEXT;
                PRAGMA user_version=3;
                """);
        }
        if (version < 4)
        {
            Run("""
                ALTER TABLE game ADD COLUMN added TEXT;
                CREATE TABLE IF NOT EXISTS rest(at TEXT NOT NULL, done INTEGER NOT NULL);
                PRAGMA user_version=4;
                """);
        }
    }

    public static int SchemaVersion => 4;
    public long UserVersion() => Query("PRAGMA user_version", r => r.GetInt64(0)).First();

    private SqliteCommand Command(string sql, object?[] args)
    {
        var c = _db.CreateCommand();
        c.CommandText = sql;
        for (var i = 0; i < args.Length; i++) c.Parameters.AddWithValue("$p" + i, args[i] ?? DBNull.Value);
        return c;
    }

    private void Run(string sql, params object?[] args) { lock (_lock) { using var c = Command(sql, args); c.ExecuteNonQuery(); } }
    private long Insert(string sql, params object?[] args) { lock (_lock) { using var c = Command(sql + "; SELECT last_insert_rowid();", args); return (long)c.ExecuteScalar()!; } }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params object?[] args)
    {
        lock (_lock)
        {
            using var c = Command(sql, args);
            using var r = c.ExecuteReader();
            var list = new List<T>();
            while (r.Read()) list.Add(map(r));
            return list;
        }
    }

    private static string Stamp(DateTime d) => d.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    private static DateTime Time(string s) => DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    private static string Str(SqliteDataReader r, int i) => r.IsDBNull(i) ? "" : r.GetString(i);
    private static double? Num(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetDouble(i);

    public string? Get(string key) => Query("SELECT value FROM cache WHERE key=$p0", r => r.GetString(0), key).FirstOrDefault();

    public void Put(string key, string value) => Run("INSERT INTO cache(key,value) VALUES($p0,$p1) ON CONFLICT(key) DO UPDATE SET value=$p1", key, value);

    public Settings LoadSettings()
    {
        var json = Query("SELECT value FROM setting WHERE key='settings'", r => r.GetString(0)).FirstOrDefault();
        if (json == null) return new Settings();
        try { return JsonSerializer.Deserialize<Settings>(json) ?? new Settings(); }
        catch (JsonException) { return new Settings(); }
    }

    public void SaveSettings(Settings s) =>
        Run("INSERT INTO setting(key,value) VALUES('settings',$p0) ON CONFLICT(key) DO UPDATE SET value=$p0", JsonSerializer.Serialize(s));

    public List<Game> Games() => Query("SELECT id,name,exe,cover,genre,developer,released,description,source,favorite,proc,banner,meta,added FROM game ORDER BY favorite DESC, name COLLATE NOCASE",
        r => new Game { Id = r.GetInt64(0), Name = r.GetString(1), ExePath = r.GetString(2), Cover = Str(r, 3), Genre = Str(r, 4), Developer = Str(r, 5), Released = Str(r, 6), Description = Str(r, 7), Source = Str(r, 8), Favorite = r.GetInt64(9) != 0, ProcessName = Str(r, 10), Banner = Str(r, 11), Details = Meta(Str(r, 12)), AddedUtc = r.IsDBNull(13) ? null : Time(r.GetString(13)) });

    private static GameDetails? Meta(string json)
    {
        if (json.Length == 0) return null;
        try { return JsonSerializer.Deserialize<GameDetails>(json); }
        catch (JsonException) { return null; }
    }

    public Game? FindByExe(string exe) => Games().FirstOrDefault(g => string.Equals(g.ExePath, exe, StringComparison.OrdinalIgnoreCase));

    public void Save(Game g)
    {
        object?[] v = [g.Name, g.ExePath, g.Cover, g.Genre, g.Developer, g.Released, g.Description, g.Source, g.Favorite ? 1 : 0, g.ProcessName, g.Banner, g.Details == null ? null : JsonSerializer.Serialize(g.Details)];
        if (g.Id == 0)
        {
            g.AddedUtc ??= DateTime.UtcNow;
            g.Id = Insert("INSERT INTO game(name,exe,cover,genre,developer,released,description,source,favorite,proc,banner,meta,added) VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12)", [.. v, Stamp(g.AddedUtc.Value)]);
        }
        else Run("UPDATE game SET name=$p0,exe=$p1,cover=$p2,genre=$p3,developer=$p4,released=$p5,description=$p6,source=$p7,favorite=$p8,proc=$p9,banner=$p10,meta=$p11 WHERE id=$p12", [.. v, g.Id]);
    }

    public void DeleteGame(long id) => Run("DELETE FROM game WHERE id=$p0", id);

    public long StartSession(long gameId, DateTime startUtc) => Insert("INSERT INTO session(game_id,start,end) VALUES($p0,$p1,$p1)", gameId, Stamp(startUtc));

    public void UpdateSession(Session s) => Run("UPDATE session SET end=$p0,avg_fps=$p1,low_fps=$p2,max_gpu=$p3,max_cpu=$p4,max_ram=$p5,avg_gpu=$p6,p95_gpu=$p7,avg_cpu=$p8,p95_cpu=$p9,idle=$p10,throttle=$p11 WHERE id=$p12",
        Stamp(s.EndUtc), s.AvgFps, s.LowFps, s.MaxGpu, s.MaxCpu, s.MaxRam, s.AvgGpu, s.P95Gpu, s.AvgCpu, s.P95Cpu, s.IdleSeconds, s.ThrottleSeconds, s.Id);

    /// <summary>A session played before Gamer Buddy, or one it missed. Starts at the given time and lasts the given length.</summary>
    public long AddManualSession(long gameId, DateTime startUtc, TimeSpan length)
    {
        var id = StartSession(gameId, startUtc);
        Run("UPDATE session SET end=$p0 WHERE id=$p1", Stamp(startUtc + length), id);
        return id;
    }

    public void DeleteSession(long id) => Run("DELETE FROM session WHERE id=$p0", id);

    public List<Session> Sessions(long? gameId = null) => Query(
        "SELECT id,game_id,start,end,avg_fps,low_fps,max_gpu,max_cpu,max_ram,avg_gpu,p95_gpu,avg_cpu,p95_cpu,idle,throttle FROM session WHERE $p0 IS NULL OR game_id=$p0 ORDER BY start DESC",
        r => new Session(r.GetInt64(0), r.GetInt64(1), Time(r.GetString(2)), Time(r.GetString(3)), Num(r, 4), Num(r, 5), Num(r, 6), Num(r, 7), Num(r, 8),
            Num(r, 9), Num(r, 10), Num(r, 11), Num(r, 12), Num(r, 13) ?? 0, Num(r, 14) ?? 0), gameId);

    public void AddSample(long sessionId, Sample s) => Run("INSERT INTO sample(session_id,at,data) VALUES($p0,$p1,$p2)", sessionId, Stamp(s.TimeUtc), JsonSerializer.Serialize(s));

    public List<Sample> Samples(long sessionId) => Query("SELECT data FROM sample WHERE session_id=$p0 ORDER BY at", r => JsonSerializer.Deserialize<Sample>(r.GetString(0))!, sessionId);

    public void Save(Alert a)
    {
        object?[] v = [a.GameId, (int)a.Part, (int)a.Level, a.Limit, a.Peak, Stamp(a.StartUtc), a.Seconds, (int)a.State, a.Seen ? 1 : 0];
        if (a.Id == 0) a.Id = Insert("INSERT INTO alert(game_id,part,level,lim,peak,start,seconds,state,seen) VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)", v);
        else Run("UPDATE alert SET game_id=$p0,part=$p1,level=$p2,lim=$p3,peak=$p4,start=$p5,seconds=$p6,state=$p7,seen=$p8 WHERE id=$p9", [.. v, a.Id]);
    }

    /// <summary>Updates readings only, so a "Solved" click is not undone by the next reading.</summary>
    public void UpdateReading(Alert a) => Run("UPDATE alert SET level=$p0,lim=$p1,peak=$p2,seconds=$p3 WHERE id=$p4", (int)a.Level, a.Limit, a.Peak, a.Seconds, a.Id);
    public void SetAlertState(long id, AlertState state) => Run("UPDATE alert SET state=$p0, seen=1 WHERE id=$p1", (int)state, id);
    public void MarkSeen(long id) => Run("UPDATE alert SET seen=1 WHERE id=$p0", id);

    public List<Alert> OpenAlerts() => Query("SELECT id,game_id,part,level,lim,peak,start,seconds,state,seen FROM alert WHERE state=0 ORDER BY start DESC",
        r => new Alert { Id = r.GetInt64(0), GameId = r.GetInt64(1), Part = (Part)r.GetInt64(2), Level = (Level)r.GetInt64(3), Limit = r.GetDouble(4), Peak = r.GetDouble(5), StartUtc = Time(r.GetString(6)), Seconds = r.GetDouble(7), State = (AlertState)r.GetInt64(8), Seen = r.GetInt64(9) != 0 });

    public long AddEvent(DateTime atUtc, string title, string kind, long? gameId) =>
        Insert("INSERT INTO event(at,title,kind,game_id) VALUES($p0,$p1,$p2,$p3)", Stamp(atUtc), title, kind, gameId);

    public List<GameEvent> Events(long? gameId = null) => Query("SELECT id,at,title,kind,game_id FROM event WHERE $p0 IS NULL OR game_id IS NULL OR game_id=$p0 ORDER BY at DESC",
        r => new GameEvent(r.GetInt64(0), Time(r.GetString(1)), r.GetString(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetInt64(4)), gameId);

    public void DeleteEvent(long id) => Run("DELETE FROM event WHERE id=$p0", id);

    public long AddMarker(long sessionId, DateTime atUtc, string note) => Insert("INSERT INTO marker(session_id,at,note) VALUES($p0,$p1,$p2)", sessionId, Stamp(atUtc), note);

    public List<Marker> Markers(long sessionId) => Query("SELECT id,session_id,at,note FROM marker WHERE session_id=$p0 ORDER BY at",
        r => new Marker(r.GetInt64(0), r.GetInt64(1), Time(r.GetString(2)), r.GetString(3)), sessionId);

    /// <summary>Raw readings are kept for 90 days. Session totals stay for ever.</summary>
    public int PruneSamples(DateTime olderThanUtc)
    {
        lock (_lock)
        {
            using var c = Command("DELETE FROM sample WHERE at < $p0", [Stamp(olderThanUtc)]);
            var n = c.ExecuteNonQuery();
            using var d = Command("DELETE FROM idle_sample WHERE at < $p0", [Stamp(DateTime.UtcNow.AddDays(-30))]);
            d.ExecuteNonQuery();
            return n;
        }
    }

    public void AddIdleSample(Sample s) => Run("INSERT INTO idle_sample(at,data) VALUES($p0,$p1)", Stamp(s.TimeUtc), JsonSerializer.Serialize(s));

    public List<Sample> IdleSamples(DateTime sinceUtc) => Query("SELECT data FROM idle_sample WHERE at >= $p0 ORDER BY at", r => JsonSerializer.Deserialize<Sample>(r.GetString(0))!, Stamp(sinceUtc));

    public long AddFinding(DateTime atUtc, string kind, string title, string detail, string process) =>
        Insert("INSERT INTO finding(at,kind,title,detail,process) VALUES($p0,$p1,$p2,$p3,$p4)", Stamp(atUtc), kind, title, detail, process);

    public List<Finding> Findings(bool openOnly = false) => Query("SELECT id,at,kind,title,detail,process,state FROM finding" + (openOnly ? " WHERE state=0" : "") + " ORDER BY at DESC LIMIT 100",
        r => new Finding(r.GetInt64(0), Time(r.GetString(1)), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt64(6) == 0));

    /// <summary>A break reminder was shown (done false) or the player said they took it (done true).</summary>
    public void AddRest(DateTime atUtc, bool done) => Run("INSERT INTO rest(at,done) VALUES($p0,$p1)", Stamp(atUtc), done ? 1 : 0);

    public List<(DateTime AtUtc, bool Done)> Rests(DateTime sinceUtc) => Query("SELECT at,done FROM rest WHERE at >= $p0 ORDER BY at", r => (Time(r.GetString(0)), r.GetInt64(1) != 0), Stamp(sinceUtc));

    public void CloseFinding(long id) => Run("UPDATE finding SET state=1 WHERE id=$p0", id);

    /// <summary>Writes a consistent copy of the whole database to a file.</summary>
    public void CopyTo(string file)
    {
        if (File.Exists(file)) File.Delete(file);
        Run("VACUUM INTO '" + file.Replace("'", "''") + "'");
    }

    public void DeleteHistory() => Run("DELETE FROM alert; DELETE FROM marker; DELETE FROM sample; DELETE FROM session; DELETE FROM idle_sample; DELETE FROM finding; DELETE FROM rest;");

    public void Export(string file)
    {
        var data = new { games = Games(), sessions = Sessions(), events = Events() };
        File.WriteAllText(file, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
    }

    public void Dispose() => _db.Dispose();
}
