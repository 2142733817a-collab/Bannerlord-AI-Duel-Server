namespace AdimiDuel_Server.Duel;

internal enum AdimiToolsRetirementState
{
    Complete,
    Waiting,
    Ready,
}

// A new round must not create replacement horses while the old riders or
// horses still exist. All riders are retired first; only then are old horses
// retired, and every native retirement request is issued at most once.
internal sealed class AdimiToolsTeamBattleRetirement<T> where T : class
{
    private readonly T[] _actors;
    private readonly T[] _mounts;
    private readonly HashSet<T> _requested = new(ReferenceEqualityComparer.Instance);

    public AdimiToolsTeamBattleRetirement(IEnumerable<T> actors, IEnumerable<T> mounts)
    {
        _actors = actors.Distinct<T>(ReferenceEqualityComparer.Instance).ToArray();
        _mounts = mounts.Distinct<T>(ReferenceEqualityComparer.Instance).ToArray();
    }

    public IReadOnlyList<T> Actors => _actors;

    public bool Advance(Func<T, AdimiToolsRetirementState> actorState, Action<T> retireActor,
        Func<T, AdimiToolsRetirementState> mountState, Action<T> retireMount)
    {
        if (!AdvanceGroup(_actors, actorState, retireActor))
        {
            return false;
        }

        return AdvanceGroup(_mounts, mountState, retireMount);
    }

    private bool AdvanceGroup(IEnumerable<T> agents, Func<T, AdimiToolsRetirementState> state, Action<T> retire)
    {
        bool complete = true;
        foreach (T agent in agents)
        {
            switch (state(agent))
            {
                case AdimiToolsRetirementState.Complete:
                    break;
                case AdimiToolsRetirementState.Ready:
                    complete = false;
                    if (_requested.Add(agent))
                    {
                        try
                        {
                            retire(agent);
                        }
                        catch
                        {
                            _requested.Remove(agent);
                            throw;
                        }
                    }

                    break;
                default:
                    complete = false;
                    break;
            }
        }

        return complete;
    }
}
