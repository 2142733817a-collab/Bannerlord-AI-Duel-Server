namespace AdimiDuel_Server.Duel;

// The server owns the roster, scores and broken targets. Keeping these rules
// independent from mission objects makes timeout and duplicate hits testable.
internal sealed class AdimiToolsArcheryContest<TPlayer, TTarget>
    where TPlayer : notnull
    where TTarget : notnull
{
    public const int MaximumPlayers = 5;
    public const double DurationSeconds = 120d;
    private const double DuplicateMissileHitWindowSeconds = 0.2d;

    private readonly Dictionary<TPlayer, int> _scores = new();
    private readonly HashSet<TTarget> _broken = new();
    private readonly Dictionary<TTarget, int> _hits = new();
    private readonly Dictionary<(TTarget Target, TPlayer Player, int Missile), double> _recentMissileHits = new();

    public bool Running { get; private set; }
    public double EndsAt { get; private set; }
    public IReadOnlyDictionary<TPlayer, int> Scores => _scores;
    public bool IsBroken(TTarget target) => _broken.Contains(target);
    public bool IsParticipant(TPlayer player) => Running && _scores.ContainsKey(player);

    public bool TryStart(IEnumerable<TPlayer> participants, double now)
    {
        if (Running || !double.IsFinite(now))
        {
            return false;
        }

        TPlayer[] roster = participants.Distinct().ToArray();
        if (roster.Length is < 1 or > MaximumPlayers)
        {
            return false;
        }

        _scores.Clear();
        foreach (TPlayer player in roster)
        {
            _scores.Add(player, 0);
        }

        _broken.Clear();
        _hits.Clear();
        _recentMissileHits.Clear();
        EndsAt = now + DurationSeconds;
        Running = true;
        return true;
    }

    // Outside a contest any player can break a target for practice. During a
    // contest, only an eligible shot from the locked roster can break/score.
    public bool TryHit(TTarget target, TPlayer player, bool eligibleShot, double now,
        int requiredHits = 1, int points = 1, int missileIndex = -1)
    {
        if (requiredHits is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredHits), "A target needs 1 to 5 hits.");
        }

        if (points is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(points), "A target awards 1 to 3 points.");
        }

        if (_broken.Contains(target) || !double.IsFinite(now))
        {
            return false;
        }

        if (Running && (now >= EndsAt || !eligibleShot || !_scores.ContainsKey(player)))
        {
            return false;
        }

        // A single projectile can generate more than one collision callback.
        // Use a short window so a recycled missile index can still be reused.
        if (missileIndex >= 0)
        {
            var missile = (target, player, missileIndex);
            if (_recentMissileHits.TryGetValue(missile, out double previous)
                && now >= previous && now - previous <= DuplicateMissileHitWindowSeconds)
            {
                return false;
            }

            _recentMissileHits[missile] = now;
        }

        int hits = _hits.GetValueOrDefault(target) + 1;
        if (hits < requiredHits)
        {
            _hits[target] = hits;
            return false;
        }

        _hits.Remove(target);
        _broken.Add(target);
        if (Running)
        {
            _scores[player] += points;
        }

        return true;
    }

    public bool IsTimeUp(double now) => Running && double.IsFinite(now) && now >= EndsAt;

    public KeyValuePair<TPlayer, int>[] Finish()
    {
        if (!Running)
        {
            return Array.Empty<KeyValuePair<TPlayer, int>>();
        }

        var results = _scores.ToArray();
        Running = false;
        EndsAt = 0d;
        _scores.Clear();
        _broken.Clear();
        _hits.Clear();
        _recentMissileHits.Clear();
        return results;
    }

    public bool ResetPractice()
    {
        if (Running)
        {
            return false;
        }

        _broken.Clear();
        _hits.Clear();
        _recentMissileHits.Clear();
        return true;
    }
}
