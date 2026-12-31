using EpinelPS.Data;
using EpinelPS.Database;

namespace EpinelPS.LobbyServer.FavoriteItem;

[GameRequest("/favoriteitem/quest/stage/clear")]
public class ClearFavoriteItemQuestStage : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqClearFavoriteItemQuestStage req = await ReadData<ReqClearFavoriteItemQuestStage>();
        User user = GetUser();
        ResClearFavoriteItemQuestStage response = new();

        FavoriteItemQuestStageRecord? stageData = GameData.Instance.GetFavoriteItemQuestStageData(req.StageId);
        if (stageData == null || req.BattleResult != 1)
        {
            await WriteDataAsync(response);
            return;
        }

        string stageMapId = GameData.Instance.GetMapIdFromChapter(stageData.ChapterId, stageData.ChapterMod);
        if (!user.FieldInfoNew.TryGetValue(stageMapId, out FieldInfoNew? field))
        {
            field = new FieldInfoNew();
            user.FieldInfoNew.Add(stageMapId, field);
        }
        if (!field.CompletedStages.Contains(req.StageId)) field.CompletedStages.Add(req.StageId);

        // The mission is done once every stage of its group is cleared
        bool groupCleared = GameData.Instance.FavoriteItemQuestStageTable.Values
            .Where(x => x.GroupId == stageData.GroupId)
            .All(x => field.CompletedStages.Contains(x.Id));

        FavoriteItemQuestRecord? questData = GameData.Instance.FavoriteItemQuestTable.Values.FirstOrDefault(x =>
            x.ConditionType == Category.FavoriteItemQuestStageGroupClear && x.ConditionValue == stageData.GroupId);

        if (groupCleared && questData != null)
        {
            NetUserFavoriteItemQuestData? quest = user.FavoriteItemQuests.FirstOrDefault(q => q.QuestId == questData.Id);
            if (quest != null) quest.Clear = true;
            else user.FavoriteItemQuests.Add(new NetUserFavoriteItemQuestData { QuestId = questData.Id, Clear = true });

            if (questData.NextQuestId > 0 && user.FavoriteItemQuests.All(q => q.QuestId != questData.NextQuestId))
            {
                user.FavoriteItemQuests.Add(new NetUserFavoriteItemQuestData { QuestId = questData.NextQuestId });
            }
        }

        JsonDb.Save();

        await WriteDataAsync(response);
    }
}

