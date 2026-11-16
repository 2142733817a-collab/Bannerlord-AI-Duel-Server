namespace AdimiDuel_Server.Duel;

// Ordinary duels can share a team arena's barrier. Both original fighters
// must stay in opposite ready boxes before the duel may acquire that barrier.
internal sealed class AdimiToolsDuelBoundaryReadiness<TBoundary, TAgent>
    where TBoundary : class
    where TAgent : class
{
    public const double HoldSeconds = 3d;
    private TBoundary? _boundary;
    private TAgent? _first;
    private TAgent? _second;
    private bool _firstInSideA;
    private double? _since;

    public TBoundary? Boundary => _boundary;

    public bool Observe(TBoundary boundary, TAgent first, TAgent second, bool firstInSideA, double now)
    {
        if (!double.IsFinite(now))
        {
            Reset();
            return false;
        }

        if (!_since.HasValue || now < _since.Value || !ReferenceEquals(_boundary, boundary)
            || !ReferenceEquals(_first, first) || !ReferenceEquals(_second, second) || _firstInSideA != firstInSideA)
        {
            _boundary = boundary;
            _first = first;
            _second = second;
            _firstInSideA = firstInSideA;
            _since = now;
        }

        return now - _since.Value >= HoldSeconds;
    }

    public void Reset()
    {
        _boundary = null;
        _first = null;
        _second = null;
        _since = null;
    }
}
