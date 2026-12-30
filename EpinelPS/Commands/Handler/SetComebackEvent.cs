using EpinelPS.Commands.Binding;
using EpinelPS.Commands.Core;
using EpinelPS.LobbyServer.Event;

namespace EpinelPS.Commands.Handler;

public class SetComebackEventParameter : ICommandParameters
{
    static ParameterDescriptor[] ICommandParameters.Descriptors => [
        Param.String(0, "state", "on or off"),
    ];

    public string State { get; init; } = "";
}

public class SetComebackEventHandler(IExecutionContext context) : BaseHandler<SetComebackEventParameter>(context)
{
    public override string Name => "set-comeback-event";
    public override string Description => "Turn the 14-day comeback event on or off for the selected user";

    protected async override Task<HandleResult> ExecuteAsync(SetComebackEventParameter parameters)
    {
        var user = context.SelectedUser;
        if (user == null)
            return new HandleResult(false, "No user selected");
        if (parameters.State is not ("on" or "off"))
            return new HandleResult(false, "Use on or off");
        if (!ComebackEvent.SetEnabled(user, parameters.State == "on"))
            return new HandleResult(false, "This game version has no comeback event");
        return new HandleResult(true, "Comeback event is " + parameters.State);
    }
}
