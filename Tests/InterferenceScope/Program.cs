using AdimiDuel_Server.Duel;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

static void Check(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

var mission = new Mission();
mission.Add(new AdimiToolsTeamBattleBehavior());
mission.Add(new AdimiToolsAiArenaBehavior());
mission.Add(new AdimiToolsArcheryBehavior());
var first = new Agent { Position = new Vec3(10, 0, 0) };
var second = new Agent { Position = new Vec3(12, 0, 0) };
bool Outside() => AdimiToolsDuelInterferenceScope.AreCombatantsOutsideBoxes(mission, new[] { first, second });

Check(Outside(), "Combatants outside all configured arenas must be protected.");
first.Position = new Vec3(1, 0, 0);
Check(!Outside(), "A combatant in a team battle Box must suppress distance eviction.");
first.Position = new Vec3(21, 0, 0);
Check(!Outside(), "A combatant in an AI Box must suppress distance eviction.");
first.Position = new Vec3(31, 0, 0);
Check(!Outside(), "A combatant in an archery arena Box must suppress distance eviction.");
first.Position = new Vec3(10, 0, 0);
second.Position = new Vec3(2, 0, 0);
Check(!Outside(), "Either combatant being inside a Box must suppress distance eviction.");
second.Position = new Vec3(12, 0, 0);
Check(Outside(), "Protection must resume when both combatants leave the Box.");

var mount = new Agent { Position = new Vec3(1, 0, 0) };
first.MountAgent = mount;
Check(!Outside(), "A mounted combatant uses the living horse's position for Box membership.");
mount.Position = new Vec3(10, 0, 0);
first.Position = new Vec3(2, 0, 0);
Check(Outside(), "A living mount outside the Box determines the rider's position.");
first.Position = new Vec3(float.NaN, 0, 0);
Check(!Outside(), "Invalid rider coordinates must not enable distance eviction, even with a valid mount.");
first.Position = new Vec3(2, 0, 0);
mount.Alive = false;
Check(!Outside(), "A dead mount must not override the combatant's position.");
first.MountAgent = null;
first.Position = new Vec3(float.NaN, 0, 0);
Check(!Outside(), "Invalid coordinates must not enable eviction.");
first.Position = new Vec3(10, 0, 0);
first.Alive = false;
Check(!Outside(), "An unavailable combatant must not enable eviction.");
Check(!AdimiToolsDuelInterferenceScope.AreCombatantsOutsideBoxes(mission, Array.Empty<Agent>()),
    "An empty battle must not enable eviction.");

Console.WriteLine("PASS: combatant Box scope, mixed locations, live mounts, and transition safety.");
