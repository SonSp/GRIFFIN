using Griffin.Common.Proto;
using Griffin.Common.Table;
using Griffin.GameServer.Handlers;

namespace Griffin.GameServer.Services;

public interface ISystemUnlockService : IGameService
{
    HashSet<uint> UnlockedSet(uint uid);
    SC_SystemUnlocks BuildUnlocksMessage(uint uid);
    IReadOnlyList<uint> NewlyUnlocked(uint uid, IReadOnlySet<uint> before);
}

public sealed class SystemUnlockService(
    ITableService tableService,
    IAccountStateService accountState,
    IPlayerLevelService playerLevel) : ISystemUnlockService
{
    private const uint NotReleasedCondition = 99999;

    /// <summary>
    /// Unimplemented / server-unsupported modes kept locked so clicking them shows their lock prompt
    /// instead of hanging the client UI:
    /// - 14000..14501, 32001: PvP / NrtPvp / Chess PvP
    /// - 19000: Guild (班组/公会, unimplemented, hangs UI if opened)
    /// </summary>
    private static readonly HashSet<uint> NeverOpen =
    [
        14000, 14001, 14002, 14003, 14004, 14005, 14006, 14007,
        14500, 14501,
        19000,
        32001,
    ];

    private Dictionary<uint, uint>? levelConds;
    private Dictionary<uint, uint[]>? stageConds;

    private Dictionary<uint, uint> LevelConditions() =>
        levelConds ??= AchievementConditions.Levels.ToDictionary(x => x.Id, x => x.Level);

    private Dictionary<uint, uint[]> StageConditions()
    {
        if (stageConds is not null)
            return stageConds;

        var map = AchievementConditions.Stages.ToDictionary(x => x.Id, x => x.Stages);
        // UnlockDetailData conditions missing from AchievementConditions.Stages:
        // 29101 = complete story 2-2 (10202) -> unlocks Battlepass (29101..29104)
        map.TryAdd(29101, [10202u]);
        return stageConds = map;
    }

    public HashSet<uint> UnlockedSet(uint uid)
    {
        var result = new HashSet<uint>();
        bool fresh = FreshStartOptions.IsEnabled;

        uint level = fresh ? playerLevel.GetLevel(uid) : 60u;
        HashSet<uint> cleared = fresh
            ? AchievementService.ClearedStages(accountState.Get<Dictionary<string, StageRecord>>(uid, "stage.records") ?? [])
            : [];

        Dictionary<uint, uint> lvlMap = LevelConditions();
        Dictionary<uint, uint[]> stgMap = StageConditions();

        foreach (UnlockData unlock in tableService.GetTable<UnlockData>())
        {
            if (TableFields.List(unlock, 3).Contains(NotReleasedCondition) || NeverOpen.Contains(unlock.Id))
                continue;

            if (fresh && !IsSatisfied(unlock, level, cleared, lvlMap, stgMap))
                continue;

            result.Add(unlock.Id);
        }

        return result;
    }

    private static bool IsSatisfied(
        UnlockData unlock,
        uint level,
        HashSet<uint> cleared,
        Dictionary<uint, uint> lvlMap,
        Dictionary<uint, uint[]> stgMap)
    {
        foreach (uint cond in unlock.Condition)
        {
            if (lvlMap.TryGetValue(cond, out uint reqLevel))
            {
                if (level < reqLevel)
                    return false;
            }
            else if (stgMap.TryGetValue(cond, out uint[]? reqStages))
            {
                if (!reqStages.Any(cleared.Contains))
                    return false;
            }
            // Non-level / non-stage conditions (tutorial groups, one-time lobby intros, unimplemented mode hooks)
            // are exempted so progression never stalls.
        }

        return true;
    }

    public SC_SystemUnlocks BuildUnlocksMessage(uint uid)
    {
        var msg = new SC_SystemUnlocks
        {
            SystemLock = new SystemUnlock
            {
                Version = 1085571,
            },
        };

        HashSet<uint> unlocked = UnlockedSet(uid);
        foreach (UnlockData unlock in tableService.GetTable<UnlockData>())
        {
            if (!unlocked.Contains(unlock.Id))
                continue;

            msg.SystemLock.Unlocks[unlock.Id] = true;
            ulong unlockTime = TableFields.U64(unlock, 12);
            if (unlockTime > 0 && unlockTime <= long.MaxValue)
                msg.SystemTime[unlock.Id] = (long)unlockTime;
        }

        return msg;
    }

    public IReadOnlyList<uint> NewlyUnlocked(uint uid, IReadOnlySet<uint> before)
    {
        HashSet<uint> now = UnlockedSet(uid);
        return now.Where(id => !before.Contains(id)).OrderBy(id => id).ToList();
    }
}
