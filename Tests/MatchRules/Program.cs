using AdimiDuel_Server.Duel;

static void Check(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

// Both the direct-duel and Box 1v1 paths use this same limit resolution. A
// changed arena selection must not override either player's personal choice.
for (int first = 0; first <= 4; first++)
{
    for (int second = 0; second <= 4; second++)
    {
        int expected = first == second && first is >= 1 and <= 3 ? first : 1;
        Check(AdimiToolsDuelModes.GetOneOnOneLimit(first, second) == expected,
            $"Direct 1v1: {first}/{second}");
        for (int arena = 1; arena <= 3; arena++)
        {
            Check(AdimiToolsDuelModes.GetTeamBattleLimit(1, 1, arena, first, second) == expected,
                $"Box 1v1: arena {arena}, players {first}/{second}");
        }
    }
}

foreach ((int sideA, int sideB) in new[] { (1, 2), (2, 1), (2, 2), (1, 5) })
{
    Check(AdimiToolsTeamBattlePolicy.IsMultiPlayerMatch(sideA, sideB), $"{sideA}v{sideB} must reset both sides.");
    for (int arena = 1; arena <= 3; arena++)
    {
        Check(AdimiToolsDuelModes.GetTeamBattleLimit(sideA, sideB, arena, 3, 1) == arena,
            $"Team match {sideA}v{sideB} should use arena format {arena}");
    }

    Check(AdimiToolsDuelModes.GetTeamBattleLimit(sideA, sideB, 0, 3, 3) == 1,
        "An invalid arena format must default to one win.");
}

Check(!AdimiToolsTeamBattlePolicy.IsMultiPlayerMatch(1, 1), "Box 1v1 must retain its existing round reset.");
Check(AdimiToolsTeamBattlePolicy.GetRoundAction(false, false) == AdimiToolsTeamRoundAction.ResetEliminatedForNextRound,
    "Box 1v1 must only respawn eliminated players between rounds.");
Check(AdimiToolsTeamBattlePolicy.GetRoundAction(false, true) == AdimiToolsTeamRoundAction.Finish,
    "A completed Box 1v1 must use its existing completion flow.");
Check(AdimiToolsTeamBattlePolicy.GetRoundAction(true, false) == AdimiToolsTeamRoundAction.ResetAllForNextRound,
    "A team series must reset both sides between rounds.");
Check(AdimiToolsTeamBattlePolicy.GetRoundAction(true, true) == AdimiToolsTeamRoundAction.ResetAllThenFinish,
    "A completed team series must reset both sides before finishing.");

// Check the actual series result, including a draw that must be replayed.
var single = new AdimiToolsTeamBattleSeries(1);
Check(!single.RecordRound(null) && single.Draws == 1, "A draw must not end the match.");
Check(single.RecordRound(true) && single.WinnerSideA == true, "One win must end a single-round match.");
var bestOfThree = new AdimiToolsTeamBattleSeries(2);
Check(!bestOfThree.RecordRound(true), "Best of three ended after the first win.");
Check(!bestOfThree.RecordRound(false), "A tied score must continue.");
Check(bestOfThree.RecordRound(true) && bestOfThree.WinnerSideA == true, "Best of three did not end at two wins.");
var bestOfFive = new AdimiToolsTeamBattleSeries(3);
Check(!bestOfFive.RecordRound(false) && !bestOfFive.RecordRound(false),
    "Best of five ended before three wins.");
Check(bestOfFive.RecordRound(false) && bestOfFive.WinnerSideA == false,
    "Best of five did not end at three wins.");

var readiness = new AdimiToolsTeamBattleReadiness<int>();
Check(!readiness.Observe(new[] { 1 }, Array.Empty<int>(), 0), "One side alone must not start the countdown.");
Check(!readiness.Observe(new[] { 1 }, Array.Empty<int>(), 10), "Waiting on one side must not accumulate readiness.");
Check(!readiness.Observe(new[] { 1 }, new[] { 2 }, 10), "The countdown starts only when both sides are present.");
Check(!readiness.Observe(new[] { 1 }, new[] { 2 }, 12.99), "Two sides must stay in their boxes for a full three seconds.");
Check(!readiness.Observe(new[] { 1 }, Array.Empty<int>(), 13), "Leaving a box must reset readiness.");
Check(!readiness.Observe(new[] { 1 }, new[] { 2 }, 13.1), "Returning must begin a fresh countdown.");
Check(!readiness.Observe(new[] { 1, 3 }, new[] { 2 }, 15), "A changed roster must restart the countdown.");
Check(!readiness.Observe(new[] { 1, 3 }, new[] { 2 }, 17.99), "A changed roster must remain stable for three full seconds.");
Check(readiness.Observe(new[] { 1, 3 }, new[] { 2 }, 18), "Both stable sides must be ready after three seconds.");
readiness.Lock();
Check(readiness.Phase == AdimiToolsTeamBattlePhase.Preparing, "The roster was not locked.");
readiness.Start();
readiness.WaitForNextRound();
readiness.StartNextRound();
readiness.End();
readiness.Reset();
Check(readiness.Phase == AdimiToolsTeamBattlePhase.Waiting, "The arena did not return to waiting.");

// A genuine 1v1 has a separate shared-barrier path. It must enforce the same
// three-second hold and reset when either actor, side, or arena changes.
Check(AdimiToolsTeamBattlePolicy.TryGetOpposingReadySides(true, false, false, true, out bool firstInA) && firstInA,
    "Both opposing ready boxes should recognize the first fighter in A.");
Check(AdimiToolsTeamBattlePolicy.TryGetOpposingReadySides(false, true, true, false, out firstInA) && !firstInA,
    "Swapping the two fighters between ready boxes is valid.");
Check(!AdimiToolsTeamBattlePolicy.TryGetOpposingReadySides(true, false, false, false, out _),
    "One triggered box must not activate the barrier.");
Check(!AdimiToolsTeamBattlePolicy.TryGetOpposingReadySides(true, false, true, false, out _),
    "Two fighters in the same box must not activate the barrier.");
Check(!AdimiToolsTeamBattlePolicy.TryGetOpposingReadySides(true, true, false, true, out _),
    "Ambiguous overlapping boxes must not activate the barrier.");
object boundary = new(), anotherBoundary = new(), firstFighter = new(), secondFighter = new(), replacement = new();
var duelReady = new AdimiToolsDuelBoundaryReadiness<object, object>();
Check(!duelReady.Observe(boundary, firstFighter, secondFighter, true, 0), "A duel cannot raise a barrier on entry.");
Check(!duelReady.Observe(boundary, firstFighter, secondFighter, true, 2.99), "A duel must wait for three seconds.");
duelReady.Reset(); // Either fighter left an opposite ready box.
Check(!duelReady.Observe(boundary, firstFighter, secondFighter, true, 3), "Re-entering must start a fresh hold.");
Check(duelReady.Observe(boundary, firstFighter, secondFighter, true, 6), "Three stable seconds must permit the barrier.");
Check(!duelReady.Observe(boundary, firstFighter, secondFighter, false, 7), "Switching boxes must restart the hold.");
Check(!duelReady.Observe(boundary, firstFighter, replacement, false, 10), "Replacing a fighter must restart the hold.");
Check(!duelReady.Observe(anotherBoundary, firstFighter, replacement, false, 13), "Changing arenas must restart the hold.");
Check(!duelReady.Observe(anotherBoundary, firstFighter, replacement, false, 12), "A reversed clock must restart the hold.");
Check(duelReady.Observe(anotherBoundary, firstFighter, replacement, false, 15), "The restarted hold must eventually complete.");
Check(!duelReady.Observe(anotherBoundary, firstFighter, replacement, false, double.NaN), "Invalid time must not activate a barrier.");

// Use the production shared-arena lease with mocked native scene objects.
// A competing match or an unavailable controller must prevent acquisition.
var sharedMission = new TaleWorlds.MountAndBlade.Mission();
var sharedBox = new TaleWorlds.MountAndBlade.VolumeBox { MinX = 0, MaxX = 10 };
var shared = AdimiToolsSharedArena.For(sharedMission, sharedBox);
var available = true;
var barrierMoves = 0;
shared.RegisterBoundary(new object(), false, new[] { new TaleWorlds.Engine.GameEntity() },
    (raised, _) => { if (raised) barrierMoves++; }, _ => { }, _ => true, () => available);
var insideA = new TaleWorlds.Library.Vec3(2, 0, 0);
var insideB = new TaleWorlds.Library.Vec3(8, 0, 0);
var outside = new TaleWorlds.Library.Vec3(12, 0, 0);
Check(ReferenceEquals(AdimiToolsSharedArena.FindFreeDuelArena(sharedMission, insideA, insideB), shared),
    "A free arena must be found for two fighters inside it.");
Check(AdimiToolsSharedArena.FindFreeDuelArena(sharedMission, insideA, outside) == null,
    "An arena cannot be selected when a fighter leaves its large Box.");
available = false;
Check(!shared.IsAvailableForDuel(insideA, insideB), "An unavailable controller must block the hold.");
available = true;
object otherMatch = new(), duelOwner = new();
Check(shared.TryAcquire(otherMatch) && !shared.IsAvailableForDuel(insideA, insideB),
    "A competing match must reserve the shared barrier.");
shared.Release(otherMatch);
Check(shared.IsAvailableForDuel(insideA, insideB) && shared.TryAcquire(duelOwner),
    "A released barrier should be available to the duel again.");
shared.Move(duelOwner, raised: true);
Check(barrierMoves == 1 && !shared.IsAvailableForDuel(insideA, insideB),
    "Only the owner may raise the barrier, which remains reserved during its match.");
shared.Release(duelOwner);

// Exercise the actual opposing-box policy, hold tracker and shared-arena
// ownership together, including a player stepping out during the hold.
var integratedHold = new AdimiToolsDuelBoundaryReadiness<AdimiToolsSharedArena, object>();
object integratedOwner = new(), integratedFirst = new(), integratedSecond = new();
bool ObserveDuelBoxes(float firstX, float secondX, double now)
{
    var firstPosition = new TaleWorlds.Library.Vec3(firstX, 0, 0);
    var secondPosition = new TaleWorlds.Library.Vec3(secondX, 0, 0);
    AdimiToolsSharedArena? candidate = AdimiToolsSharedArena.FindFreeDuelArena(sharedMission, firstPosition, secondPosition);
    bool opposite = AdimiToolsTeamBattlePolicy.TryGetOpposingReadySides(firstX is >= 1 and <= 3, firstX is >= 7 and <= 9,
        secondX is >= 1 and <= 3, secondX is >= 7 and <= 9, out bool inA);
    if (candidate == null || !opposite)
    {
        integratedHold.Reset();
        return false;
    }

    if (!integratedHold.Observe(candidate, integratedFirst, integratedSecond, inA, now) || !candidate.TryAcquire(integratedOwner))
    {
        return false;
    }

    candidate.Move(integratedOwner, raised: true);
    return true;
}

int movesBeforeHold = barrierMoves;
Check(!ObserveDuelBoxes(2, 5, 0) && !ObserveDuelBoxes(2, 8, 1), "Entering only one box must not raise the barrier.");
Check(!ObserveDuelBoxes(2, 8, 3.99), "The barrier must remain down until three full seconds have passed.");
Check(!ObserveDuelBoxes(2, 5, 4), "Leaving a ready box must not raise the barrier.");
Check(!ObserveDuelBoxes(2, 8, 5) && !ObserveDuelBoxes(2, 8, 7.99), "Re-entering must restart the full hold.");
Check(ObserveDuelBoxes(2, 8, 8) && barrierMoves == movesBeforeHold + 1,
    "The shared barrier must rise once after both fighters hold opposite boxes for three seconds.");
shared.Release(integratedOwner);

// Native relations may be changed while a match is running. Only the four
// relations belonging to this arena should be repaired, and stable states
// must not cause repeated network broadcasts.
var relations = new Dictionary<(string, string), bool>
{
    [("A", "B")] = true, [("B", "A")] = true,
    [("A", "A")] = true, [("B", "B")] = true,
    [("other", "other")] = true, [("other", "A")] = true,
};
var writes = new List<(string First, string Second, bool Hostile)>();
bool IsEnemy(string first, string second) => relations.GetValueOrDefault((first, second));
void SetEnemy(string first, string second, bool hostile)
{
    writes.Add((first, second, hostile));
    relations[(first, second)] = hostile;
}

Check(AdimiToolsTeamBattleRelations.Repair("A", "B", true, IsEnemy, SetEnemy) == 0 && writes.Count == 0,
    "Stable TK-on relations must not be broadcast again.");
relations[("A", "A")] = false;
relations[("B", "A")] = false;
Check(AdimiToolsTeamBattleRelations.Repair("A", "B", true, IsEnemy, SetEnemy) == 2,
    "A lost enemy or TK relation must be restored.");
Check(IsEnemy("A", "A") && IsEnemy("B", "A") && IsEnemy("other", "other") && IsEnemy("other", "A"),
    "Repair must not change another arena's relations.");
writes.Clear();
Check(AdimiToolsTeamBattleRelations.Repair("A", "B", false, IsEnemy, SetEnemy) == 2,
    "TK-off relations must make both sides friendly to themselves.");
Check(!IsEnemy("A", "A") && !IsEnemy("B", "B") && IsEnemy("A", "B") && IsEnemy("B", "A"),
    "TK-off must leave the opposing sides hostile.");
writes.Clear();
Check(AdimiToolsTeamBattleRelations.Repair("A", "B", false, IsEnemy, SetEnemy) == 0 && writes.Count == 0,
    "Stable TK-off relations must not be broadcast again.");
relations[("A", "A")] = false;
relations[("B", "B")] = false;
bool sawRepairFailure = false;
try
{
    AdimiToolsTeamBattleRelations.Repair("A", "B", true, IsEnemy, (first, second, hostile) =>
    {
        if (first == "A" && second == "A")
        {
            throw new InvalidOperationException("Simulated native relation failure");
        }

        SetEnemy(first, second, hostile);
    });
}
catch (AggregateException)
{
    sawRepairFailure = true;
}

Check(sawRepairFailure && IsEnemy("B", "B") && !IsEnemy("A", "A"),
    "A failed native update must be reported after attempting the other side.");

// A survivor and a fallen player both belong to the reset, but a horse must
// not be removed until the surviving rider has released the old actor.
object survivor = new(), fallen = new(), oldHorse = new(), otherRiderHorse = new();
var actorStates = new Dictionary<object, AdimiToolsRetirementState>
{
    [survivor] = AdimiToolsRetirementState.Ready,
    [fallen] = AdimiToolsRetirementState.Complete,
};
var mountStates = new Dictionary<object, AdimiToolsRetirementState>
{
    [oldHorse] = AdimiToolsRetirementState.Ready,
    [otherRiderHorse] = AdimiToolsRetirementState.Complete,
};
var retiredActors = new List<object>();
var retiredMounts = new List<object>();
var retirement = new AdimiToolsTeamBattleRetirement<object>(new[] { survivor, fallen }, new[] { oldHorse, otherRiderHorse });
bool AdvanceRetirement() => retirement.Advance(actor => actorStates[actor], actor => retiredActors.Add(actor),
    mount => mountStates[mount], mount => retiredMounts.Add(mount));
Check(!AdvanceRetirement() && retiredActors.SequenceEqual(new[] { survivor }) && retiredMounts.Count == 0,
    "All old riders must retire before a horse is removed.");
actorStates[survivor] = AdimiToolsRetirementState.Waiting;
Check(!AdvanceRetirement() && retiredActors.Count == 1 && retiredMounts.Count == 0,
    "A retiring rider must be awaited without issuing duplicate fade requests.");
actorStates[survivor] = AdimiToolsRetirementState.Complete;
mountStates[oldHorse] = AdimiToolsRetirementState.Waiting;
Check(!AdvanceRetirement() && retiredMounts.Count == 0,
    "A horse must wait while native rider links are unresolved.");
mountStates[oldHorse] = AdimiToolsRetirementState.Ready;
Check(!AdvanceRetirement() && retiredMounts.SequenceEqual(new[] { oldHorse }),
    "Only the unoccupied old horse should be retired.");
Check(!AdvanceRetirement() && retiredMounts.Count == 1,
    "An already requested horse retirement must not be repeated.");
mountStates[oldHorse] = AdimiToolsRetirementState.Complete;
Check(AdvanceRetirement(), "Round respawns may start after the old riders and horses are released.");
object retryActor = new();
var retryRetirement = new AdimiToolsTeamBattleRetirement<object>(new[] { retryActor }, Array.Empty<object>());
int attempts = 0;
try
{
    retryRetirement.Advance(_ => AdimiToolsRetirementState.Ready, _ => { attempts++; throw new InvalidOperationException(); },
        _ => AdimiToolsRetirementState.Complete, _ => { });
}
catch (InvalidOperationException)
{
}

retryRetirement.Advance(_ => AdimiToolsRetirementState.Ready, _ => attempts++,
    _ => AdimiToolsRetirementState.Complete, _ => { });
Check(attempts == 2, "A failed retirement request must be eligible for retry.");

Console.WriteLine("PASS: 1v1/team rules, series, TK relation repair, and rider/horse retirement ordering.");

// Exercise the real priority planner against the original, unbounded rules.
// Apply only some batches to model failed sends. A plan alone cannot change state.
static void CheckMarkerBatches()
{
    const int observer = -1;
    var random = new Random(12345);
    var planner = new AdimiToolsDuelMarkerVisibility<int>();
    var hidden = new HashSet<int>();
    float[] ranges = { 0f, 75f * 75f, 76f * 76f, 80f * 80f, 80f * 80f + 1f, float.NaN, -1f, float.PositiveInfinity };
    for (int pass = 0; pass < 400; pass++)
    {
        var targets = new List<DuelMarkerTarget<int>>();
        for (int i = 0; i < 180; i++)
        {
            int peer = random.Next(-1, 90);
            targets.Add(new(peer, ranges[random.Next(ranges.Length)], random.Next(6) != 0,
                random.Next(8) == 0, random.Next(4) == 0, random.Next(4) == 0));
        }

        bool enabled = pass % 13 != 0;
        var eligible = targets.Where(t => enabled && t.Peer != observer).DistinctBy(t => t.Peer)
            .Where(t => t.IsActive && !t.IsInDuel).ToArray();
        var ordinary = eligible.Where(t => !t.MustShow && !t.MustHide && float.IsFinite(t.DistanceSquared)
            && t.DistanceSquared >= 0f).ToArray();
        var show = eligible.Where(t => t.MustShow && hidden.Contains(t.Peer)).Select(t => t.Peer).Take(8).ToList();
        var hide = eligible.Where(t => !t.MustShow && t.MustHide && !hidden.Contains(t.Peer))
            .Select(t => t.Peer).Take(8 - show.Count).ToList();
        show.AddRange(ordinary.Where(t => hidden.Contains(t.Peer) && t.DistanceSquared <= 5625f)
            .Select(t => t.Peer).Take(8 - show.Count - hide.Count));
        hide.AddRange(ordinary.Where(t => !hidden.Contains(t.Peer) && t.DistanceSquared > 6400f)
            .Select(t => t.Peer).Take(8 - show.Count - hide.Count));

        var batch = planner.Plan(observer, targets, enabled);
        Check(batch.Hide.SequenceEqual(hide) && batch.Restore.SequenceEqual(show), $"Marker priorities changed on pass {pass}.");
        if (pass % 5 != 0)
        {
            planner.Commit(batch);
            hidden.ExceptWith(show);
            hidden.UnionWith(hide);
        }
    }

    planner.ResetObserver(observer);
    var far = Enumerable.Range(0, 1000).Select(i => new DuelMarkerTarget<int>(i, 6401f, true, false));
    var initial = planner.Plan(observer, far, true);
    Check(initial.Hide.SequenceEqual(Enumerable.Range(0, 8)), "Crowded batch exceeded its budget or reordered targets.");
    planner.Commit(initial);
    var edge = new DuelMarkerTarget<int>[]
    {
        new(0, 5625f, true, false), new(1, 5626f, true, false),
        new(8, 6400f, true, false), new(9, 6401f, true, false),
    };
    var next = planner.Plan(observer, edge, true);
    Check(next.Restore.SequenceEqual(new[] { 0 }) && next.Hide.SequenceEqual(new[] { 9 }), "Marker distance boundaries changed.");
    Check(initial.Hide.SequenceEqual(Enumerable.Range(0, 8)), "A later plan mutated an earlier batch.");
    Console.WriteLine("PASS: 400 marker comparisons, skipped commits, 1,000 targets and distance boundaries.");
}

CheckMarkerBatches();
