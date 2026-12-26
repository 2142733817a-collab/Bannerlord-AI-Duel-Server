using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using AdimiDuel_Server.Duel;

// Optional check against a built server DLL and the installed engine assemblies.
// Null inputs would fail immediately if either real producer passed its guard.
if (args.Length == 3 && args[0] == "compiled")
{
    // A previous deployment's opt-in variable must not bypass the code switch.
    Environment.SetEnvironmentVariable("ADIMI_RECORD_MATCHES", "1");
    string binary = Path.GetFullPath(args[1]);
    string engineDirectory = Path.GetFullPath(args[2]);
    AssemblyLoadContext.Default.Resolving += (context, name) =>
    {
        string dependency = Path.Combine(engineDirectory, name.Name + ".dll");
        return File.Exists(dependency) ? context.LoadFromAssemblyPath(dependency) : null;
    };

    Assembly server = AssemblyLoadContext.Default.LoadFromAssemblyPath(binary);
    Type policy = server.GetType("AdimiDuel_Server.Duel.AdimiToolsMatchRecording", throwOnError: true)!;
    PropertyInfo enabledProperty = policy.GetProperty("Enabled", BindingFlags.Static | BindingFlags.NonPublic)!;
    if ((bool)enabledProperty.GetValue(null)!) throw new InvalidOperationException("Compiled capture was enabled.");

    Type store = server.GetType("AdimiDuel_Server.Duel.AdimiToolsAiLearningStore", throwOnError: true)!;
    MethodInfo enqueue = store.GetMethod("TryEnqueue", BindingFlags.Static | BindingFlags.Public)!;
    if ((bool)enqueue.Invoke(null, new object?[] { null })!) throw new InvalidOperationException("Compiled store accepted a record.");
    Type pvp = server.GetType("AdimiDuel_Server.Duel.AdimiToolsPvpLearningBehavior", throwOnError: true)!;
    object pvpObject = RuntimeHelpers.GetUninitializedObject(pvp);
    MethodInfo pvpBegin = pvp.GetMethod("Begin", BindingFlags.Instance | BindingFlags.NonPublic)!;
    pvpBegin.Invoke(pvpObject, new object?[] { null, null, 0, null });

    Type ai = server.GetType("AdimiDuel_Server.Duel.AdimiToolsAiArenaBehavior", throwOnError: true)!;
    object aiObject = RuntimeHelpers.GetUninitializedObject(ai);
    MethodInfo aiBegin = ai.GetMethod("BeginLearning", BindingFlags.Instance | BindingFlags.NonPublic)!;
    aiBegin.Invoke(aiObject, new object?[] { null, null, null });
    Console.WriteLine("PASS: compiled AI/PvP entry points and store remain disabled with the old opt-in variable set.");
    return;
}

if (args.Length != 1 || args[0] is not ("paused" or "enabled"))
{
    throw new ArgumentException("Pass paused or enabled in a fresh process.");
}

Environment.SetEnvironmentVariable("ADIMI_RECORD_MATCHES", args[0] == "enabled" ? "1" : null);
string temporaryRoot = Path.GetFullPath(Path.GetTempPath());
string directory = Path.Combine(temporaryRoot, "adimi-recording-test-" + Guid.NewGuid().ToString("N"));
Environment.SetEnvironmentVariable("ADIMI_AI_TRAINING_PATH", directory);

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(!AdimiToolsMatchRecording.Enabled, "Recording is not disabled in code.");
foreach (string? setting in new string?[] { null, "", "0", "true", "yes", "1", " 1 " })
{
    Environment.SetEnvironmentVariable("ADIMI_RECORD_MATCHES", setting);
    Check(!AdimiToolsMatchRecording.Enabled, "An environment setting enabled capture.");
}

AdimiToolsAiLearningEpisode MakeEpisode(string type) => new()
{
    Id = Guid.NewGuid().ToString("N"),
    MatchType = type,
    StartedUtc = DateTime.UtcNow.ToString("O"),
    DurationSeconds = 1,
    Outcome = "aborted",
};

foreach (string type in new[] { "ai", "pvp", "team_pvp" })
{
    Check(!AdimiToolsAiLearningStore.TryEnqueue(MakeEpisode(type)), "Paused store accepted " + type);
}
Check(!Directory.Exists(directory), "A rejected record initialized the writer.");

Directory.CreateDirectory(directory);
string journal = Path.Combine(directory, "episodes.jsonl");
string original = "{\"Id\":\"" + Guid.NewGuid().ToString("N") + "\",\"Valid\":false,\"SoloAttributedWin\":false}\n";
File.WriteAllText(journal, original, new UTF8Encoding(false));
AdimiToolsAiLearningStore.EnsureInitialized();

foreach (string type in new[] { "ai", "pvp", "team_pvp" })
{
    Check(!AdimiToolsAiLearningStore.TryEnqueue(MakeEpisode(type)),
        "Paused store accepted a record after initialization for " + type);
}

var field = typeof(AdimiToolsAiLearningStore).GetField("Instance", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new InvalidOperationException("The test could not access the store instance.");
var lazy = (Lazy<AdimiToolsAiLearningStoreInstance>)field.GetValue(null)!;
Check(await lazy.Value.CompleteAsync(TimeSpan.FromSeconds(10)), "The test writer did not complete.");

string result = File.ReadAllText(journal);
Check(result.StartsWith(original, StringComparison.Ordinal), "Existing records changed.");
Check(result.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length == 1,
    "Unexpected number of saved match records.");

// Only remove the unique test directory that this process created in Temp.
string fullDirectory = Path.GetFullPath(directory);
Check(fullDirectory.StartsWith(temporaryRoot, StringComparison.OrdinalIgnoreCase)
    && Path.GetFileName(fullDirectory).StartsWith("adimi-recording-test-", StringComparison.Ordinal),
    "Refusing to remove a directory outside the test location.");
Directory.Delete(fullDirectory, recursive: true);
Console.WriteLine($"PASS: recording disabled ({args[0]} environment), AI/PvP/team queue and existing journal preservation.");

// Copy only in this assertion helper. Production consumes each borrowed row
// before advancing to the next one, including rows split across reads.
static void CheckJournalReader()
{
    static string?[] Rows(byte[] bytes, int offset = 0, long? count = null)
    {
        using var stream = new MemoryStream(bytes) { Position = offset };
        return AdimiToolsAiLearningStoreInstance.ReadBorrowedJournalLines(stream, count ?? bytes.Length - offset)
            .Select(row => row.HasValue ? Encoding.UTF8.GetString(row.Value.Span) : null).ToArray();
    }

    byte[] text = Encoding.UTF8.GetBytes("\uFEFFone\r\n\n\r\n\uFEFFtwo\n");
    Check(Rows(text).SequenceEqual(new[] { "one", "", "", "\uFEFFtwo" }), "BOM or empty row handling changed.");
    Check(Rows(text, 0, 8).SequenceEqual(new[] { "one" }), "Scan passed the committed prefix.");
    Check(Rows(text, 11).Single() == "\uFEFFtwo", "A mid-stream BOM was discarded.");
    Check(Rows(Array.Empty<byte>()).Length == 0, "Empty input created a row.");
    foreach (int length in new[] { 65534, 65535, 65536, 65537, 131079 })
    {
        string payload = new string('p', length);
        Check(Rows(Encoding.UTF8.GetBytes(payload + "\r\nnext\n")).SequenceEqual(new[] { payload, "next" }),
            $"Chunk boundary failed at {length}.");
    }

    foreach (int count in new[] { text.Length - 1, text.Length + 1 })
    {
        try
        {
            Rows(text, 0, count);
            throw new InvalidOperationException("A partial or missing committed row was accepted.");
        }
        catch (IOException) { }
    }

    const int cap = 16 * 1024 * 1024;
    byte[] large = new byte[cap + 10];
    Array.Fill(large, (byte)'x');
    large[0] = 0xef;
    large[1] = 0xbb;
    large[2] = 0xbf;
    large[cap + 3] = (byte)'\r';
    large[cap + 4] = (byte)'\n';
    large[^1] = (byte)'\n';
    static int[] Sizes(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return AdimiToolsAiLearningStoreInstance.ReadBorrowedJournalLines(stream, bytes.Length)
            .Select(row => row?.Length ?? -1).ToArray();
    }

    Check(Sizes(large).SequenceEqual(new[] { cap, 4 }), "Full-sized row with BOM and CRLF was lost.");
    large[0] = (byte)'x';
    Check(Sizes(large).SequenceEqual(new[] { -1, 4 }), "An oversized row blocked a later record.");
    large[cap + 4] = (byte)'x';
    large[cap + 6] = (byte)'\n';
    Check(Sizes(large).SequenceEqual(new[] { -1, 2 }), "Overlimit discard did not resynchronize.");

    // Detect the old per-row copy without timing the test or measuring the JSON parser.
    byte[] bulk = new byte[4 * 1024 * 1024];
    for (int i = 1023; i < bulk.Length; i += 1024) bulk[i] = (byte)'\n';
    long before = GC.GetAllocatedBytesForCurrentThread();
    int[] lengths = Sizes(bulk);
    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    Check(lengths.Length == 4096 && lengths.All(n => n == 1023), "Bulk scan changed record sizes.");
    Check(allocated < bulk.Length / 2, "The reader allocated a full copy of the journal.");
    Console.WriteLine($"PASS: journal boundaries and size limits. Reader and result lengths allocated {allocated} bytes for 4 MiB.");
}

static void CheckPolicyRebuild()
{
    var samples = new List<AdimiToolsAiTrainingSample>();
    for (int n = 1; n <= 25; n++)
    {
        var sample = new AdimiToolsAiTrainingSample
        {
            Version = 1, Sequence = n, EpisodeId = Guid.NewGuid().ToString("N"),
            Ai = new AdimiToolsAiTrainingAi
            {
                Players = 1, Bots = 1, AveragePlayerHealth = 100, AverageBotHealth = 200,
                Duration = 8, TotalTeamDamage = 200,
                Contributors = { new AdimiToolsAiTrainingContributor
                {
                    InitialHealth = 100, DamageDealt = 200, DirectionTotal = 1, Up = 1,
                } },
            },
        };
        samples.Add(AdimiToolsAiTrainingSampleCodec.Decode(AdimiToolsAiTrainingSampleCodec.Encode(sample)));
    }

    foreach (int n in new[] { 19, 20, 24, 25 })
    {
        var trainer = AdimiToolsAiTrainingSampleCodec.Rebuild(samples.Take(n), n);
        Check(trainer.Samples == n && (trainer.Current?.Samples ?? 0) == (n < 20 ? 0 : n < 25 ? 20 : 25),
            $"Unexpected publication threshold at {n}.");
    }

    var policy = AdimiToolsAiTrainingSampleCodec.Rebuild(samples, 25).Current!;
    Check(policy.PickDirection(0.624) == 0 && policy.PickDirection(0.625) == 1
        && policy.PickDirection(0.75) == 2 && policy.PickDirection(0.875) == 3,
        "Direction probabilities lost their uniform prior.");
    var excluded = samples.Take(6).Select(s => Guid.ParseExact(s.EpisodeId, "N")).ToHashSet();
    var reviewed = AdimiToolsAiTrainingSampleCodec.Rebuild(samples, 25, excluded);
    Check(reviewed.Samples == 19 && reviewed.Current == null, "Excluded episodes influenced the policy.");
    Console.WriteLine("PASS: compact samples, policy thresholds, bounded direction probabilities and review exclusions.");
}

CheckJournalReader();
CheckPolicyRebuild();

static async Task CheckMixedJournalAsync()
{
    var temp = Directory.CreateTempSubdirectory("adimi-mixed-");
    try
    {
        byte[] Row(bool ai) => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            Id = Guid.NewGuid().ToString("N"), Valid = true, SoloAttributedWin = ai,
            MatchType = ai ? "ai" : "pvp", Padding = new string('a', 70000),
        });
        byte[] first = Row(false);
        byte[] second = Row(true);
        byte[] compressed = AdimiToolsAiLearningCodec.Encode(second, 16 * 1024 * 1024);
        Check(compressed.Length < second.Length, "Fixture failed to exercise gzip.");
        string path = Path.Combine(temp.FullName, "episodes.jsonl");
        string journalText = Encoding.UTF8.GetString(first) + "\r\n" + Encoding.UTF8.GetString(compressed)
            + "\ninvalid\n" + Encoding.UTF8.GetString(first) + "\n";
        File.WriteAllText(path, journalText, new UTF8Encoding(true));
        var instance = new AdimiToolsAiLearningStoreInstance(temp.FullName);
        Check(await instance.CompleteAsync(TimeSpan.FromSeconds(15)), "Mixed journal indexing did not finish.");
        var counts = instance.GetCounts();
        Check(counts.ValidRounds == 2 && counts.SoloAttributedWins == 1 && counts.Errors == 1,
            $"Mixed journal counts changed. Valid {counts.ValidRounds}, wins {counts.SoloAttributedWins}, errors {counts.Errors}.");
        Check(File.ReadAllText(path) == journalText, "Indexing rewrote an existing journal.");
        Console.WriteLine("PASS: mixed JSON/gzip rows, bad row recovery and episode deduplication.");
    }
    finally
    {
        temp.Delete(recursive: true);
    }
}

await CheckMixedJournalAsync();
