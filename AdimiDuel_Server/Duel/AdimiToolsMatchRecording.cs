namespace AdimiDuel_Server.Duel;

// Capture is opt-in and fixed for the lifetime of the server process so that
// a round cannot be partly recorded after a setting change.
internal static class AdimiToolsMatchRecording
{
    internal const string EnvironmentVariable = "ADIMI_RECORD_MATCHES";
    private static readonly bool RecordingEnabled = IsEnabledSetting(Environment.GetEnvironmentVariable(EnvironmentVariable));

    internal static bool Enabled => RecordingEnabled;

    internal static bool IsEnabledSetting(string? setting)
        => string.Equals(setting?.Trim(), "1", StringComparison.Ordinal);
}
