using AdimiDuel_Training;

// The production background writer resolves the directory. These tests never
// start a match or create a journal in the user's application data folder.
const string variable = "ADIMI_LOCAL_TRAINING_PATH";
string previous = Environment.GetEnvironmentVariable(variable);
var scratch = Directory.CreateTempSubdirectory("adimi-settings-");
string module = scratch.FullName;
string config = Path.Combine(module, "TrainingSettings.xml");
string expectedDefault = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AdimiDuelTraining");

void Verify(string expected)
{
    using var recorder = new TrainingEpisodeRecorder(module);
    if (!SpinWait.SpinUntil(() => recorder.ResolvedRoot != null || recorder.Errors != 0, TimeSpan.FromSeconds(10)))
        throw new TimeoutException("Directory resolution did not complete.");
    if (expected == null)
    {
        if (recorder.ResolvedRoot != null || recorder.Errors == 0)
            throw new InvalidOperationException("Malformed settings must report an error.");
        return;
    }

    if (recorder.Errors != 0 || recorder.ResolvedRoot != Path.GetFullPath(expected))
        throw new InvalidOperationException("Unexpected training root. " + recorder.LastError);
    if (Path.GetDirectoryName(recorder.SessionDirectory) != Path.Combine(expected, "selfplay")
        || Path.GetDirectoryName(recorder.LocalPlayerSessionDirectory) != Path.Combine(expected, "local_player_ai"))
        throw new InvalidOperationException("Session directories must keep each mode separate.");
}

try
{
    Environment.SetEnvironmentVariable(variable, null);
    Verify(expectedDefault);
    File.Copy(Path.Combine(AppContext.BaseDirectory, "TrainingSettings.xml"), config);
    Verify(expectedDefault);
    File.WriteAllText(config, "<TrainingSettings><DataDirectory value='custom-folder'/></TrainingSettings>");
    Verify(Path.Combine(module, "custom-folder"));
    string absolute = Path.Combine(module, "existing-data");
    new System.Xml.Linq.XElement("TrainingSettings", new System.Xml.Linq.XElement("DataDirectory",
        new System.Xml.Linq.XAttribute("value", absolute))).Save(config);
    Verify(absolute);
    File.WriteAllText(config, "<TrainingSettings />");
    Verify(null);
    string external = Path.Combine(module, "launcher-override");
    Environment.SetEnvironmentVariable(variable, external);
    Verify(external);
    Console.WriteLine("PASS: bundled and missing settings, relative and absolute paths, invalid XML shape, launcher override and session isolation.");
}
finally
{
    Environment.SetEnvironmentVariable(variable, previous);
    scratch.Delete(recursive: true);
}
