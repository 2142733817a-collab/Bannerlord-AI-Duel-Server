using System.Reflection;
using System.Runtime.Loader;
using AdimiDuel_Server.Duel;
using AdimiToolsShared.ChatCommands;
using NetworkMessages.FromClient;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

if (args.Length == 3 && args[0] == "compiled")
{
    string engineDirectory = Path.GetFullPath(args[2]);
    AssemblyLoadContext.Default.Resolving += (context, name) =>
    {
        string dependency = Path.Combine(engineDirectory, name.Name + ".dll");
        return File.Exists(dependency) ? context.LoadFromAssemblyPath(dependency) : null;
    };

    Assembly server = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1]));
    Type componentType = server.GetType("AdimiToolsShared.ChatCommands.ChatCommandsComponent", throwOnError: true)!;
    object component = Activator.CreateInstance(componentType)!;
    var commandsField = componentType.GetField("_commands", BindingFlags.Instance | BindingFlags.NonPublic)!;
    var registered = ((Array)commandsField.GetValue(component)!).Cast<object>().ToArray();
    var names = registered.Select(command => (string)command.GetType().GetProperty("Name")!.GetValue(command)!).ToArray();
    if (!names.Contains("spec") || !names.Contains("play")) throw new InvalidOperationException("Spectator commands were not registered in the built DLL.");
    Console.WriteLine("PASS: compiled server DLL registers spectator and return commands.");
    return;
}

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

static bool Chat(ChatCommandsComponent commands, NetworkCommunicator network, string text, bool team)
{
    string name = team ? "HandleClientEventPlayerMessageTeam" : "HandleClientEventPlayerMessageAll";
    var method = typeof(ChatCommandsComponent).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
    object message = team ? new PlayerMessageTeam(text) : new PlayerMessageAll(text);
    return (bool)method.Invoke(commands, new[] { network, message })!;
}

var commands = new ChatCommandsComponent();
var f = new Fixture();
f.Peer.HasSpawnedAgentVisuals = true;
GameNetwork.Sent.Clear();
Check(!Chat(commands, f.Network, "!spec", false), "spectate command must be consumed");
Check(ReferenceEquals(f.Peer.Team, f.Spectators), "enter spectator team");
Check(f.Peer.ControlledAgent == null && f.Lobby.Despawns == 1, "normal player is removed by lobby");
Check(!f.Peer.HasSpawnedAgentVisuals && GameNetwork.Sent.OfType<RemoveAgentVisualsForPeer>().Count() == 1,
    "old spawn preview is cleared and replicated");
Check(f.Peer.Culture == "empire" && f.Duel.Cancelled == 1, "culture preserved and invitations cancelled");
Check(f.Network.Messages.Last().Contains("!play"), "spectator receives return instructions");

int messageCount = f.Network.Messages.Count;
Check(!Chat(commands, f.Network, "!观战", true), "Chinese spectator alias is consumed");
Check(f.Lobby.Despawns == 1 && f.Network.Messages.Count == messageCount + 1, "repeated spectate has no side effects");
AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig[f.Peer.Peer.Id] = new() { RespawnEquip = "old weapon", NoWeaponTreshold = 1, FirstToLimit = 3 };
AdimiToolsMissionMultiplayerDuel.PlayerDuelData.PlayerDuelList[f.Peer.Peer.Id] = new();
Check(!Chat(commands, f.Network, "!play", true), "return command works via spectator team chat");
Check(ReferenceEquals(f.Peer.Team, f.Players) && f.Spawning.Selections == 1, "return to player team and select a troop");
Check(f.Peer.Culture == "empire", "return preserves chosen culture");
var config = AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig[f.Peer.Peer.Id];
Check(config.RespawnEquip == null && config.NoWeaponTreshold == 0 && config.FirstToLimit == 3,
    "return clears stale duel equipment without changing personal match format");
Check(!AdimiToolsMissionMultiplayerDuel.PlayerDuelData.PlayerDuelList.ContainsKey(f.Peer.Peer.Id), "return clears stale duel state");
Check(!Chat(commands, f.Network, "!return", false), "return alias is consumed");
Check(f.Spawning.Selections == 1, "repeated return has no side effects");
Check(Chat(commands, f.Network, "!unknown", false), "unrelated chat command remains available to other handlers");

f = new Fixture();
f.Lobby.DeferRemoval = true;
AdimiToolsSpectator.Change(f.Network, false);
AdimiToolsSpectator.Change(f.Network, true);
Check(ReferenceEquals(f.Peer.Team, f.Spectators) && f.Spawning.Selections == 0, "return waits for old character removal");
f.Peer.ControlledAgent = null;
Check(!Chat(commands, f.Network, "!参战", true), "Chinese return alias is consumed");
Check(ReferenceEquals(f.Peer.Team, f.Players) && f.Spawning.Selections == 1, "return succeeds after removal");

foreach (var mode in new[] { "duel", "despawn", "ai", "ai pending", "team" })
{
    f = new Fixture();
    switch (mode)
    {
        case "duel": f.Duel.Busy = true; break;
        case "despawn": f.Duel.CanDespawn = false; break;
        case "ai": f.Ai.Reserved = true; break;
        case "ai pending": f.Ai.Pending = true; break;
        case "team": f.Teams.Reserved = true; break;
    }
    AdimiToolsSpectator.Change(f.Network, false);
    Check(ReferenceEquals(f.Peer.Team, f.Players) && f.Lobby.Despawns == 0, $"{mode} blocks spectator switch");
    Check(f.Network.Messages.Last().Contains("对局"), $"{mode} provides a reason");
}

f = new Fixture();
f.Peer.TeamInitialPerkInfoReady = false;
AdimiToolsSpectator.Change(f.Network, false);
Check(ReferenceEquals(f.Peer.Team, f.Players) && f.Lobby.Despawns == 0, "equipment switch blocks spectator entry");

f = new Fixture();
f.Peer.Team = new Team(BattleSideEnum.Defender);
AdimiToolsSpectator.Change(f.Network, false);
Check(f.Lobby.Despawns == 0 && f.Peer.Team.Side == BattleSideEnum.Defender, "another team is not changed");

f = new Fixture();
f.Peer.Team = f.Spectators;
f.Peer.ControlledAgent = null;
f.Teams.Reserved = true;
AdimiToolsSpectator.Change(f.Network, true);
Check(ReferenceEquals(f.Peer.Team, f.Spectators) && f.Spawning.Selections == 0, "reserved spectator cannot rejoin a live match");
f.Teams.Reserved = false;
f.Network.IsWatcher = true;
AdimiToolsSpectator.Change(f.Network, true);
Check(ReferenceEquals(f.Peer.Team, f.Spectators) && f.Spawning.Selections == 0, "native watcher cannot bypass join restrictions");
f.Network.IsWatcher = false;
f.Network.IsStreamer = true;
AdimiToolsSpectator.Change(f.Network, true);
Check(ReferenceEquals(f.Peer.Team, f.Spectators) && f.Spawning.Selections == 0, "native streamer cannot bypass join restrictions");

f = new Fixture();
f.Lobby.ThrowOnDespawn = true;
AdimiToolsSpectator.Change(f.Network, false);
Check(ReferenceEquals(f.Peer.Team, f.Players), "failed despawn restores original team");
Check(f.Network.Messages.Last().Contains("未完成"), "failed entry is reported");

f = new Fixture();
f.Peer.Team = f.Spectators;
f.Peer.ControlledAgent = null;
f.Spawning.ThrowOnRequest = true;
AdimiToolsSpectator.Change(f.Network, true);
Check(ReferenceEquals(f.Peer.Team, f.Spectators), "failed class selection restores spectator team");
Check(f.Network.Messages.Last().Contains("未完成"), "failed return is reported");

f = new Fixture();
f.Network.IsConnectionActive = false;
AdimiToolsSpectator.Change(f.Network, false);
Check(f.Lobby.Despawns == 0 && ReferenceEquals(f.Peer.Team, f.Players), "disconnected peer is ignored");
f.Network.IsConnectionActive = true;
f.Network.IsSynchronized = false;
AdimiToolsSpectator.Change(f.Network, false);
Check(f.Lobby.Despawns == 0 && ReferenceEquals(f.Peer.Team, f.Players), "unsynchronized peer is ignored");

Console.WriteLine("PASS: spectator chat, transitions, match guards, cleanup, and rollback.");

sealed class Fixture
{
    public Team Players { get; } = new(BattleSideEnum.Attacker);
    public Team Spectators { get; } = new(BattleSideEnum.None);
    public MissionPeer Peer { get; } = new();
    public NetworkCommunicator Network { get; } = new();
    public MissionLobbyComponent Lobby { get; } = new();
    public AdimiToolsDuelSpawningBehavior Spawning { get; } = new();
    public AdimiToolsMissionMultiplayerDuel Duel { get; } = new();
    public AdimiToolsAiArenaBehavior Ai { get; } = new();
    public AdimiToolsTeamBattleBehavior Teams { get; } = new();

    public Fixture()
    {
        var mission = new Mission { AttackerTeam = Players, SpectatorTeam = Spectators };
        mission.Add(Duel);
        mission.Add(Ai);
        mission.Add(Teams);
        mission.Add(Lobby);
        mission.Add(new SpawnComponent { SpawningBehavior = Spawning });
        Mission.Current = mission;
        Peer.Team = Players;
        Peer.ControlledAgent = new Agent();
        Network.MissionPeer = Peer;
        GameNetwork.IsServer = true;
    }
}
