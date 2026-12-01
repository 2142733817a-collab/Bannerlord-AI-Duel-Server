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
