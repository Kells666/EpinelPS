using EpinelPS.Commands.Binding;
using EpinelPS.Commands.Core;
using EpinelPS.Database;

namespace EpinelPS.Commands.Handler;

public class SetCashPacksParameter : ICommandParameters
{
    static ParameterDescriptor[] ICommandParameters.Descriptors => [
        Param.String(0, "state", "on or off"),
    ];

    public string State { get; init; } = "";
}

public class SetCashPacksHandler(IExecutionContext context) : BaseHandler<SetCashPacksParameter>(context)
{
    public override string Name => "set-cash-packs";
    public override string Description => "Hand out the paid shop packages and 30-day cards at every reset, on or off";

    protected async override Task<HandleResult> ExecuteAsync(SetCashPacksParameter parameters)
    {
        var user = context.SelectedUser;
        if (user == null)
            return new HandleResult(false, "No user selected");
        if (parameters.State is not ("on" or "off"))
            return new HandleResult(false, "Use on or off");

        user.AutoCashPacks = parameters.State == "on";
        JsonDb.Save();
        return new HandleResult(true, "Saved");
    }
}
