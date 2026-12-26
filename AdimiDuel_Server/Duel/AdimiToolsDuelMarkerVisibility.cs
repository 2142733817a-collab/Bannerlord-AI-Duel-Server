namespace AdimiDuel_Server.Duel;

/// <summary>Distance and AI reservation policy independent of engine, network and client UI objects.</summary>
internal sealed class AdimiToolsDuelMarkerVisibility<TPeer>
    where TPeer : notnull
{
    public const float RestoreDistance = 75f;
    public const float HideDistance = 80f;
    public const int MaximumChangesPerBatch = 8;

    private readonly Dictionary<TPeer, HashSet<TPeer>> _hidden = new();

    public DuelMarkerBatch<TPeer> Plan(TPeer observer, IEnumerable<DuelMarkerTarget<TPeer>> targets, bool canUpdate)
    {
        if (!canUpdate)
        {
            return new(observer, Array.Empty<TPeer>(), Array.Empty<TPeer>());
        }

        // Only eight changes can reach this observer. Keep the first eight
        // candidates in each priority class, even when the arena is crowded.
        List<TPeer>? teammates = null, forced = null, nearby = null, distant = null;
        _hidden.TryGetValue(observer, out HashSet<TPeer>? hidden);
        var seen = new HashSet<TPeer>();
        foreach (DuelMarkerTarget<TPeer> target in targets)
        {
            if (EqualityComparer<TPeer>.Default.Equals(target.Peer, observer)
                || !seen.Add(target.Peer)
                || !target.IsActive
                || target.IsInDuel)
            {
                continue;
            }

            bool wasHidden = hidden?.Contains(target.Peer) ?? false;
            if (target.MustShow)
            {
                if (wasHidden)
                {
                    AddCandidate(ref teammates, target.Peer);
                }

                continue;
            }

            if (target.MustHide)
            {
                if (!wasHidden)
                {
                    AddCandidate(ref forced, target.Peer);
                }

                continue;
            }

            if (!float.IsFinite(target.DistanceSquared) || target.DistanceSquared < 0f)
            {
                continue;
            }

            if (wasHidden && target.DistanceSquared <= RestoreDistance * RestoreDistance)
            {
                AddCandidate(ref nearby, target.Peer);
            }
            else if (!wasHidden && target.DistanceSquared > HideDistance * HideDistance)
            {
                AddCandidate(ref distant, target.Peer);
            }
        }

        // Reserve slots for both roster changes before admitting distance changes.
        int showCount = teammates?.Count ?? 0;
        int hideCount = Math.Min(forced?.Count ?? 0, MaximumChangesPerBatch - showCount);
        int remaining = MaximumChangesPerBatch - showCount - hideCount;
        int restoreCount = Math.Min(nearby?.Count ?? 0, remaining);
        return new(observer, Merge(forced, hideCount, distant, remaining - restoreCount),
            Merge(teammates, showCount, nearby, restoreCount));
    }

    private static void AddCandidate(ref List<TPeer>? list, TPeer peer)
    {
        list ??= new List<TPeer>(MaximumChangesPerBatch);
        if (list.Count < MaximumChangesPerBatch)
        {
            list.Add(peer);
        }
    }

    private static IReadOnlyList<TPeer> Merge(List<TPeer>? priority, int reserved, List<TPeer>? ordinary, int available)
    {
        if (priority == null)
        {
            if (ordinary == null || available == 0)
            {
                return Array.Empty<TPeer>();
            }

            if (ordinary.Count > available)
            {
                ordinary.RemoveRange(available, ordinary.Count - available);
            }

            return ordinary;
        }

        if (priority.Count > reserved)
        {
            priority.RemoveRange(reserved, priority.Count - reserved);
        }

        if (ordinary != null)
        {
            for (int i = 0; i < available && i < ordinary.Count; i++)
            {
                priority.Add(ordinary[i]);
            }
        }

        return priority;
    }

    // A plan changes our knowledge only once all native sends completed.
    public void Commit(DuelMarkerBatch<TPeer> batch)
    {
        if (batch.IsEmpty)
        {
            return;
        }

        if (!_hidden.TryGetValue(batch.Observer, out HashSet<TPeer>? hidden))
        {
            hidden = new();
            _hidden.Add(batch.Observer, hidden);
        }

        hidden.ExceptWith(batch.Restore);
        hidden.UnionWith(batch.Hide);
    }

    // The real DuelEnded message restores both participants in every client.
    public void OnRealDuelEnded(TPeer first, TPeer second)
    {
        foreach (HashSet<TPeer> hidden in _hidden.Values)
        {
            hidden.Remove(first);
            hidden.Remove(second);
        }
    }

    // A directed AI display DuelEnded restores this target in one client only.
    public void OnTargetRestored(TPeer observer, TPeer target)
    {
        if (_hidden.TryGetValue(observer, out HashSet<TPeer>? hidden))
        {
            hidden.Remove(target);
        }
    }

    public void ResetObserver(TPeer observer)
    {
        _hidden.Remove(observer);
    }

    public Dictionary<TPeer, TPeer[]> GetHiddenSnapshot()
    {
        return _hidden.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
    }

    public void RemovePeer(TPeer peer)
    {
        _hidden.Remove(peer);
        foreach (HashSet<TPeer> hidden in _hidden.Values)
        {
            hidden.Remove(peer);
        }
    }
}

internal enum DuelMarkerOperationKind
{
    StartTarget,
    StartSelf,
    EndSelf,
}

internal readonly record struct DuelMarkerTarget<TPeer>(TPeer Peer, float DistanceSquared, bool IsActive, bool IsInDuel,
    bool MustHide = false, bool MustShow = false)
    where TPeer : notnull;

internal readonly record struct DuelMarkerOperation<TPeer>(DuelMarkerOperationKind Kind, TPeer Peer)
    where TPeer : notnull;

internal sealed class DuelMarkerBatch<TPeer>
    where TPeer : notnull
{
    public TPeer Observer { get; }
    public IReadOnlyList<TPeer> Hide { get; }
    public IReadOnlyList<TPeer> Restore { get; }
    public bool IsEmpty => Hide.Count == 0 && Restore.Count == 0;

    public DuelMarkerBatch(TPeer observer, IReadOnlyList<TPeer> hide, IReadOnlyList<TPeer> restore)
    {
        Observer = observer;
        Hide = hide;
        Restore = restore;
    }

    // Every operation is its own reliable native module event. This is ordered,
    // not an assertion that the native client renders the whole batch atomically.
    public IEnumerable<DuelMarkerOperation<TPeer>> Operations()
    {
        foreach (TPeer peer in Restore)
        {
            yield return new(DuelMarkerOperationKind.StartTarget, peer);
            yield return new(DuelMarkerOperationKind.EndSelf, Observer);
        }

        if (Hide.Count > 0)
        {
            foreach (TPeer peer in Hide)
            {
                yield return new(DuelMarkerOperationKind.StartTarget, peer);
            }

            yield return new(DuelMarkerOperationKind.StartSelf, Observer);
            yield return new(DuelMarkerOperationKind.EndSelf, Observer);
        }
    }
}
