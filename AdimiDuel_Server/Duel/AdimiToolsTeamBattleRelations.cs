namespace AdimiDuel_Server.Duel;

// Keep each running arena's native team relations consistent without touching
// any other arena. The delegates also allow the policy to be checked offline.
internal static class AdimiToolsTeamBattleRelations
{
    public static int Repair<T>(T sideA, T sideB, bool friendlyFire,
        Func<T, T, bool> isEnemy, Action<T, T, bool> setEnemy)
    {
        var failures = new List<Exception>();
        int repaired = 0;

        void Ensure(T first, T second, bool expected)
        {
            try
            {
                if (isEnemy(first, second) != expected)
                {
                    setEnemy(first, second, expected);
                    repaired++;
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        Ensure(sideA, sideB, true);
        Ensure(sideB, sideA, true);
        Ensure(sideA, sideA, friendlyFire);
        Ensure(sideB, sideB, friendlyFire);
        if (failures.Count != 0)
        {
            throw new AggregateException(failures);
        }

        return repaired;
    }
}
