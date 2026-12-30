using EpinelPS.Database;
using EpinelPS.Utils;
using EpinelPS.Commands.Core;
using EpinelPS.Commands.Binding;

namespace EpinelPS.Commands.Handler;

public class ClearLostSectorParameter : ICommandParameters
{
    static ParameterDescriptor[] ICommandParameters.Descriptors => [
        Param.String(0, "sectorId", "The Lost Sector to clear"),
    ];

    public string SectorId { get; init; } = "";
}

public class ClearLostSectorHandler(IExecutionContext context) : BaseHandler<ClearLostSectorParameter>(context)
{
    public override string Name => "clear-lost-sector";
    public override string Description => "Clear every fight of a Lost Sector and collect all its rewards for the selected user";

    protected async override Task<HandleResult> ExecuteAsync(ClearLostSectorParameter parameters)
    {
        var user = context.SelectedUser;
        if (user == null)
            return new HandleResult(false, "No user selected");
        if (!int.TryParse(parameters.SectorId, out int sectorId))
            return new HandleResult(false, "Unknown sector");

        var (chests, error) = LostSectorHelper.ClearAll(user, sectorId);
        if (error != null)
            return new HandleResult(false, error);
        JsonDb.Save();
        return new HandleResult(true, $"Collected {chests} chests");
    }
}
