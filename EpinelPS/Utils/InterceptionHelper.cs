using EpinelPS.Data;
using EpinelPS.Database;

namespace EpinelPS.Utils;

public static class InterceptionHelper
{
    public static InterceptionClearResult Clear(User user, int type, int id, long damage = 0)
    {
        InterceptionClearResult response = new();

        //if (type != 1 && type != 2) throw new Exception("unknown interception type");

        int conditionReward;
        int percentRewardGroup;
        if (type == 0 || type == 1)
        {
            conditionReward = GameData.Instance.InterceptNormal[id].ConditionRewardGroup;
            percentRewardGroup = GameData.Instance.InterceptNormal[id].PercentConditionRewardGroup;
        }
        else
        {
            conditionReward = GameData.Instance.InterceptSpecial[id].ConditionRewardGroup;
            percentRewardGroup = GameData.Instance.InterceptSpecial[id].PercentConditionRewardGroup;
        }


        int normReward = GameData.Instance.GetConditionReward(conditionReward, damage);
        if (normReward != 0)
        {
            response.NormalReward = RewardUtils.RegisterRewardsForUser(user, normReward);
        }
        else
        {
            Logging.WriteLine($"unable to find reward which meets condition of damage {damage} and group {conditionReward}");
        }

        int percentReward = GameData.Instance.GetConditionReward(percentRewardGroup, damage);
        if (percentReward != 0)
        {
            response.BonusReward = RewardUtils.RegisterRewardsForUser(user, percentReward);
        }

        JsonDb.Save();

        return response;
    }

    /// <summary>Unlike normal interception, the module and gear boxes here are rolled at the game's own odds.</summary>
    public static InterceptionClearResult ClearAnomalous(User user, int id, long damage)
    {
        if (!GameData.Instance.InterceptAnomalous.TryGetValue(id, out var record))
            throw new BadHttpRequestException($"Unknown anomalous interception {id}", 404);

        InterceptionClearResult response = new();
        int reward = GameData.Instance.GetConditionReward(record.ConditionRewardGroup, damage);
        if (reward != 0) response.NormalReward = RewardUtils.RegisterRewardsForUser(user, reward);

        List<NetRewardData> bonus = [];
        foreach (var group in record.PercentConditionRewardGroups)
        {
            int percentReward = GameData.Instance.GetConditionReward(group.PercentConditionRewardGroup, damage);
            if (percentReward != 0) bonus.Add(RewardUtils.RegisterRewardsForUser(user, percentReward, rollPercentages: true));
        }
        if (bonus.Count > 0) response.BonusReward = NetUtils.MergeRewards(bonus, user);
        return response;
    }
}

public class InterceptionClearResult
{
    public NetRewardData NormalReward = new();
    public NetRewardData BonusReward = new();
}
