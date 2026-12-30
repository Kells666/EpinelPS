using EpinelPS.Database;
using EpinelPS.Utils;
using EpinelPS.Commands.Core;
using EpinelPS.Commands.Binding;

namespace EpinelPS.Commands.Handler;

public class CollectMapItemsParameter : ICommandParameters
{
    static ParameterDescriptor[] ICommandParameters.Descriptors => [
        Param.String(0, "mapId", "The map to collect all pickups on"),
    ];

    public string MapId { get; init; } = "";
}

public class CollectMapItemsHandler(IExecutionContext context) : BaseHandler<CollectMapItemsParameter>(context)
{
    public override string Name => "collect-map-items";
    public override string Description => "Collect every remaining pickup on a map the selected user has entered";

    protected async override Task<HandleResult> ExecuteAsync(CollectMapItemsParameter parameters)
    {
        var user = context.SelectedUser;
        if (user == null)
            return new HandleResult(false, "No user selected");
        if (!MapItemHelper.GetMaps(user).Any(m => m.MapId == parameters.MapId))
            return new HandleResult(false, "Unknown map, or the user has not entered it yet");

        int count = MapItemHelper.CollectAll(user, parameters.MapId);
        JsonDb.Save();
        return new HandleResult(true, $"Collected {count} items");
    }
}
