using AdimiDuel_Server.Duel;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

if (args.Length == 1 && args[0] == "en")
{
    Environment.SetEnvironmentVariable(AdimiToolsMessageLanguage.EnvironmentVariable, "en");
    string text = AdimiToolsDuelGuidanceText.Get(AdimiToolsDuelGuidanceKind.Archery);
    if (text != "The archery range is being prepared. Stay tuned!")
        throw new InvalidOperationException("English archery notice is incorrect.");
    Console.WriteLine("PASS: English archery notice.");
    return;
}

Environment.SetEnvironmentVariable(AdimiToolsMessageLanguage.EnvironmentVariable, "zh");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string spectatorHint = AdimiToolsDuelGuidanceText.GetSpectatorUsage();
Check(spectatorHint.Contains("!spec") && spectatorHint.Contains("!play"), "Spectator hint must show both commands");

static (MissionPeer peer, NetworkCommunicator network, Agent agent) AddPlayer(Mission mission, int id, float x)
{
    var network = new NetworkCommunicator();
    network.VirtualPlayer.Id = id;
    var peer = new MissionPeer { Network = network };
    var agent = new Agent { MissionPeer = peer, Position = new Vec3(x, 0, 0), Index = id };
    peer.ControlledAgent = agent;
    network.Peer = peer;
    mission.AllAgents.Add(agent);
    GameNetwork.NetworkPeers.Add(network);
    return (peer, network, agent);
}

var mission = new Mission();
Mission.Current = mission;
var duels = new AdimiToolsMissionMultiplayerDuel();
var teams = new AdimiToolsTeamBattleBehavior();
var ai = new AdimiToolsAiArenaBehavior();
var archery = new AdimiToolsArcheryBehavior();
mission.Add(duels);
mission.Add(teams);
mission.Add(ai);
mission.Add(archery);

var boxOne = new VolumeBox { MinX = 0, MaxX = 10 };
var teamEntity = new GameEntity("team", "adimi_team_area");
teamEntity.AddScript(boxOne);
mission.Scene.Entities.Add(teamEntity);
var boxTwo = new VolumeBox { MinX = 20, MaxX = 25 };
var aiEntity = new GameEntity("ai", "adimi_ai_area");
aiEntity.AddScript(boxTwo);
mission.Scene.Entities.Add(aiEntity);
var archeryBox = new VolumeBox { MinX = 30, MaxX = 40 };
var archeryEntity = new GameEntity("archery", "adimi_archery_area");
archeryEntity.AddScript(archeryBox);
mission.Scene.Entities.Add(archeryEntity);

var (peer, network, actor) = AddPlayer(mission, 1, -10);
var destination = new GameEntity("target") { Frame = new MatrixFrame { origin = new Vec3(100, 0, 0) } };

void Portal(float x, bool shouldTeleport, string scenario)
{
    actor.Position = new Vec3(x, 0, 0);
    int teleports = actor.Teleports;
    int messages = network.Messages.Count;
    int broadcasts = GameNetwork.Broadcasts;
    AdimiToolsTeleportDoors.TeleportToTarget(actor, destination);
    Check(actor.Teleports == teleports + (shouldTeleport ? 1 : 0), scenario + ": wrong teleport result");
    Check(GameNetwork.Broadcasts == broadcasts + (shouldTeleport ? 1 : 0), scenario + ": wrong network broadcast");
    Check(network.Messages.Count == messages + (shouldTeleport ? 0 : 1), scenario + ": wrong denial notification");
}

Portal(-10, true, "normal portal");
duels.Fighters.Add(peer);
Portal(-10, false, "duel participant outside Box");
duels.Fighters.Clear();
teams.Fighters.Add(peer);
Portal(-10, false, "team participant outside Box");
Check(network.Messages[^1].Contains("组队对战"), "Existing team preparation message changed");
teams.Fighters.Clear();
ai.Fighters.Add(peer);
Portal(-10, false, "AI challenge participant outside Box");
ai.Fighters.Clear();
archery.Fighters.Add(peer);
Portal(-10, false, "optional archery participant outside Box");
archery.Fighters.Clear();

duels.FightingAreas.Add(boxOne);
Portal(5, false, "bystander in duel Box");
Portal(22, true, "unrelated inactive Box during duel");
Portal(-10, true, "outside active duel Box");
duels.FightingAreas.Clear();
duels.FightingAreas.Add(archeryBox);
Portal(35, false, "bystander in archery Box during a real duel");
Portal(5, true, "other Box while a duel is in the archery area");
duels.FightingAreas.Clear();
teams.FightingAreas.Add(boxOne);
Portal(5, false, "bystander in team Box");
teams.FightingAreas.Clear();
ai.FightingAreas.Add(boxTwo);
Portal(22, false, "bystander in AI Box");
Portal(5, true, "unrelated inactive Box during AI fight");
ai.FightingAreas.Clear();
Portal(22, true, "Box after fight ends");
archery.Active = true;
Portal(35, false, "optional active archery area");
Portal(22, true, "outside optional archery area");
archery.Active = false;

teams.FightingAreas.Add(boxOne);
var mount = new Agent { Position = new Vec3(5, 0, 0) };
actor.MountAgent = mount;
Portal(-10, false, "mounted player uses mount ground position");
mount.Alive = false;
Portal(-10, true, "dead mount does not determine position");
actor.MountAgent = null;
teams.FightingAreas.Clear();

var door = new AdimiToolsTeleportDoors();
door.SetupDoor(destination);
duels.Fighters.Add(peer);
actor.Position = new Vec3(-10, 0, 0);
int beforeLegacy = actor.Teleports;
door.OnUse(actor, 0);
Check(actor.Teleports == beforeLegacy, "Legacy standing point bypassed combat restriction");
duels.Fighters.Clear();
door.OnUse(actor, 0);
Check(actor.Teleports == beforeLegacy + 1, "Legacy standing point stopped working outside combat");

var (_, network2, actor2) = AddPlayer(mission, 2, -10);
var (_, network3, _) = AddPlayer(mission, 3, 35);
actor.Position = new Vec3(-10, 0, 0);
var guidance = new AdimiToolsDuelGuidanceBehavior { Mission = mission };
guidance.AfterStart();
void Tick(double time) { mission.CurrentTime = time; guidance.OnMissionTick(0.25f); }
const string archeryMessage = "射手场地正在完善中，敬请期待！";
int Hints(NetworkCommunicator n) => n.AdminMessages.Count(message => message.Message == archeryMessage && message.Banner);

Tick(0);
Check(Hints(network) == 0 && Hints(network2) == 0, "No range hint outside archery Box");
Check(Hints(network3) == 1, "A player spawning inside the range receives the targeted banner");
Check(network3.GuidanceSounds == 0, "A concurrent first-spawn hint does not add a second sound");
Check(network3.AdminMessages.Count == 1 && !network3.Messages.Contains(archeryMessage),
    "The range hint uses one admin packet instead of a duplicate ordinary chat line");
actor.Position = new Vec3(35, 0, 0);
Tick(0.5);
Check(Hints(network) == 1, "First entry must show the requested range message");
Check(network.AdminMessages.Count == 1 && network.AdminMessages[0].Banner, "The range message enables the top banner");
Check(Hints(network2) == 0, "A player's entry must not send another player an announcement");
actor2.Position = new Vec3(35, 0, 0);
Tick(1);
Check(Hints(network2) == 1, "Cooldown must be independent for each player");
actor.Position = new Vec3(-10, 0, 0);
Tick(2);
actor.Position = new Vec3(35, 0, 0);
Tick(10);
Check(Hints(network) == 1, "Reentry during cooldown must be silent");

var respawn = new Agent { MissionPeer = peer, Position = new Vec3(35, 0, 0) };
mission.AllAgents.Add(respawn);
peer.ControlledAgent = respawn;
Tick(20);
Check(Hints(network) == 1, "Respawning must not bypass the five-minute cooldown");
Tick(301);
Check(Hints(network) == 1, "Waiting inside the Box must not repeat the entry message");
respawn.Position = new Vec3(-10, 0, 0);
Tick(301.5);
respawn.Position = new Vec3(35, 0, 0);
Tick(302);
Check(Hints(network) == 2, "Reentry after five minutes must show the message again");
Check(Hints(network2) == 1, "One player's cooldown must not change another's");

// Run the real selector scope and real anvil hit logic with a simulated team
// behavior. The team-scoped and personal-scoped values must stay independent.
var selectorMission = new Mission();
Mission.Current = selectorMission;
var selectorArea = new VolumeBox { MinX = 0, MaxX = 10 };
var selectorTeams = new AdimiToolsTeamBattleBehavior { ModeArea = selectorArea };
selectorMission.Add(selectorTeams);
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Unavailable,
    "An empty arena cannot select a mode");
var (firstPeer, firstNetwork, firstActor) = AddPlayer(selectorMission, 101, 4);
AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig.Clear();
AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig.Add(101, new() { FirstToLimit = 1 });
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Personal,
    "One player must select personal mode");
var selectorEntity = new GameEntity("barrel", AdimiToolsDuelModes.CycleTag)
    { Frame = new MatrixFrame { origin = new Vec3(4, 0, 0) } };
var selector = new TestModeAnvil { GameEntity = selectorEntity };
selector.Hit(firstActor);
Check(AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig[101].FirstToLimit == 2 && selectorTeams.TeamTarget == 1,
    "One-player barrel hit must change only the hitter's personal setting");
Check(firstNetwork.Messages[^1].Contains("个人赛制"), "Personal selection must identify itself");

var (secondPeer, _, secondActor) = AddPlayer(selectorMission, 102, 5);
AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig.Add(102, new() { FirstToLimit = 1 });
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Personal,
    "Two players must still select personal mode");
selector.Hit(secondActor);
Check(AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig[102].FirstToLimit == 2
    && AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig[101].FirstToLimit == 2 && selectorTeams.TeamTarget == 1,
    "Each of two players must change only their own setting");

var (thirdPeer, thirdNetwork, thirdActor) = AddPlayer(selectorMission, 103, 30);
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Personal,
    "A player outside this arena must not change its selector scope");
thirdActor.Position = new Vec3(6, 0, 0);
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Team,
    "Three players in the large Box must select team mode");
selector.Hit(firstActor);
Check(selectorTeams.TeamTarget == 2 && AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig[101].FirstToLimit == 2,
    "Three-player barrel hit must change the team setting only");

thirdPeer.Team = selectorMission.SpectatorTeam;
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Personal,
    "Spectators must not count as participants");
thirdPeer.Team = new Team();
thirdNetwork.IsConnectionActive = false;
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Personal,
    "Disconnected players must not count");
thirdNetwork.IsConnectionActive = true;
thirdNetwork.IsSynchronized = false;
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Personal,
    "Unsynchronized players must not count");
thirdNetwork.IsSynchronized = true;
thirdActor.Alive = false;
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Personal,
    "Dead players must not count");
thirdActor.Alive = true;
thirdActor.Position = new Vec3(30, 0, 0);
var thirdMount = new Agent { IsHuman = false, Position = new Vec3(6, 0, 0) };
selectorMission.AllAgents.Add(thirdMount);
thirdActor.MountAgent = thirdMount;
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Team,
    "A mounted player's ground position must determine arena membership");
thirdMount.Alive = false;
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Personal,
    "Dead mounts and AI must not count as players");
selectorMission.AllAgents.Add(new Agent { Position = new Vec3(7, 0, 0) });
Check(AdimiToolsModeSelectorPolicy.ForArena(selectorMission, selectorArea) == AdimiToolsModeSelectorScope.Personal,
    "An AI agent without a controlling player must not count");

selector.Hit(firstActor);
Check(AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig[101].FirstToLimit == 3 && selectorTeams.TeamTarget == 2,
    "Returning to two players must resume independent personal selection");
selectorTeams.ModeActive = true;
selector.Hit(firstActor);
Check(AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig[101].FirstToLimit == 3 && selectorTeams.TeamTarget == 2,
    "A locked arena must not change either setting");
selectorTeams.ModeActive = false;
selectorTeams.ActiveFighters.Add(firstPeer);
selectorEntity.Frame = new MatrixFrame { origin = new Vec3(-10, 0, 0) };
firstActor.Position = new Vec3(-10, 0, 0);
selector.Hit(firstActor);
Check(AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig[101].FirstToLimit == 3,
    "A team fighter cannot change personal format at an outside selector");
Check(firstNetwork.Messages[^1].Contains("对局进行中"), "A locked personal selector must explain the refusal");
selectorTeams.ActiveFighters.Clear();
firstPeer.Team!.IsDefender = true;
Check(AdimiToolsModeSelectorPolicy.IsPersonalLocked(selectorMission, firstPeer), "A real duel must lock personal format");
firstPeer.Team.IsDefender = false;
Check(!AdimiToolsModeSelectorPolicy.IsPersonalLocked(selectorMission, firstPeer), "A free player must be able to select");

Console.WriteLine("PASS: portal and hint checks; live-player mode scope and independent personal/team selection.");

internal sealed class TestModeAnvil : AdimiToolsDuelFt7Anvil
{
    public void Hit(Agent actor)
    {
        var weapon = new MissionWeapon { CurrentUsageItem = new TaleWorlds.Core.WeaponComponentData { IsMeleeWeapon = true } };
        _ = OnHit(actor, 1, GameEntity.GlobalPosition, new Vec3(0, 0, 0), in weapon, 0, new ScriptComponentBehavior(),
            out _, out _, out _, out _);
    }
}
