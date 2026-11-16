using AdimiDuel_Server.Duel;

static void Check(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

var game = new AdimiToolsArcheryContest<string, int>();
Check(game.TryHit(1, "practice", false, 0), "Practice hit did not break the target.");
Check(!game.TryHit(1, "practice", false, 1), "The same target broke twice.");
Check(!game.TryStart(Array.Empty<string>(), 10), "A contest without contestants started.");
Check(!game.TryStart(new[] { "a", "b", "c", "d", "e", "f" }, 10), "More than five contestants started.");
Check(game.TryStart(new[] { "a", "b" }, 10), "Two contestants did not start.");
Check(!game.IsBroken(1), "Starting should reset practice targets.");
Check(!game.ResetPractice(), "Manual reset must not interrupt a contest.");
Check(!game.TryHit(1, "outsider", true, 11), "An outsider broke a competition target.");
Check(!game.TryHit(1, "a", false, 11), "A non-eligible attack broke a competition target.");
Check(game.TryHit(1, "a", true, 11), "An eligible hit did not score.");
Check(!game.TryHit(1, "b", true, 12), "A target scored twice.");
Check(game.TryHit(2, "b", true, 129.999), "A hit before the deadline did not score.");
Check(!game.TryHit(3, "a", true, 130), "A hit at the deadline scored.");
Check(game.IsTimeUp(130) && !game.IsTimeUp(129.999), "The contest deadline is wrong.");
var result = game.Finish();
Check(result.Length == 2 && result.All(pair => pair.Value == 1), "The final tied scores are wrong.");
Check(!game.Running && !game.IsBroken(1) && !game.IsBroken(2), "The finished contest did not reset.");
Check(game.TryStart(new[] { "solo" }, 200), "A solo contest should be allowed.");
Check(game.Finish().Single().Value == 0, "A participant without a hit should remain in the results.");
Check(game.TryHit(3, "practice", true, 300) && game.ResetPractice() && !game.IsBroken(3),
    "The idle reset did not restore the target.");

for (int required = 1; required <= 5; required++)
{
    for (int points = 1; points <= 3; points++)
    {
        var contest = new AdimiToolsArcheryContest<string, int>();
        Check(contest.TryStart(new[] { "a", "b" }, 0), "Configured target contest failed to start.");
        for (int hit = 1; hit < required; hit++)
        {
            Check(!contest.TryHit(10, "a", true, hit, required, points), "A target broke before its configured hit count.");
            Check(!contest.IsBroken(10) && contest.Scores["a"] == 0, "A partial hit broke or scored a target.");
        }

        Check(contest.TryHit(10, "b", true, required, required, points), "The final hit did not break the target.");
        Check(contest.Scores["a"] == 0 && contest.Scores["b"] == points, "Points did not go to the last shooter.");
        Check(!contest.TryHit(10, "a", true, required + 1, required, points), "A broken target scored twice.");
    }
}

var partial = new AdimiToolsArcheryContest<string, int>();
Check(!partial.TryHit(3, "practice", true, 0, 3, 2, 11), "First practice hit should be partial.");
Check(partial.ResetPractice(), "Practice reset failed.");
Check(!partial.TryHit(3, "practice", true, 1, 3, 2, 11), "Practice reset did not clear partial hits and missile history.");
Check(partial.TryStart(new[] { "a", "b" }, 2), "Contest should reset partial practice damage.");
Check(!partial.TryHit(3, "outsider", true, 3, 3, 2, 12), "Outsider hit was accepted.");
Check(!partial.TryHit(3, "a", false, 3, 3, 2, 13), "Non-arrow hit was accepted.");
Check(!partial.TryHit(3, "a", true, 3, 3, 2, 14), "First valid hit should be partial.");
Check(!partial.TryHit(3, "a", true, 3.1, 3, 2, 14), "A duplicate projectile callback should be ignored.");
Check(!partial.TryHit(3, "a", true, 3.1, 3, 2, 15), "Second distinct valid hit should be partial.");
Check(partial.TryHit(3, "b", true, 3.1, 3, 2, 16), "Third distinct valid hit should break the target.");
Check(partial.Scores["a"] == 0 && partial.Scores["b"] == 2, "Partial hits must not change the recipient or points.");
Check(!partial.TryHit(6, "a", true, 3.2, 2, 3, 20)
    && partial.TryHit(6, "b", true, 3.2, 2, 3, 20), "Different shooters must not share a missile deduplication key.");
Check(!partial.TryHit(7, "a", true, 3.3, 2, 1, 30)
    && partial.TryHit(7, "a", true, 3.51, 2, 1, 30), "A missile index reused after the collision window must remain usable.");
Check(!partial.TryHit(4, "a", true, 4, 3, 1), "First hit on a separate target should be partial.");
partial.Finish();
Check(partial.TryStart(new[] { "a" }, 20), "Restart after finish failed.");
Check(!partial.TryHit(4, "a", true, 21, 3, 1) && !partial.TryHit(4, "a", true, 22, 3, 1)
    && partial.TryHit(4, "a", true, 23, 3, 1), "Finishing did not clear partial hits.");
Check(!partial.TryHit(5, "a", true, 140, 2, 3), "A hit at the deadline must not be accepted.");
Console.WriteLine("PASS: target hit counts, weighted scores, final-shooter ownership, deduplication and all resets.");
