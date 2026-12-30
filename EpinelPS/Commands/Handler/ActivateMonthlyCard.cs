using EpinelPS.Commands.Binding;
using EpinelPS.Commands.Core;
using EpinelPS.Database;
using EpinelPS.LobbyServer.Shop.InApp;

namespace EpinelPS.Commands.Handler;

public class ActivateMonthlyCardParameter : ICommandParameters
{
    static ParameterDescriptor[] ICommandParameters.Descriptors => [
        Param.String(0, "cardId", "The 30-day card to turn on"),
    ];

    public string CardId { get; init; } = "";
}

public class ActivateMonthlyCardHandler(IExecutionContext context) : BaseHandler<ActivateMonthlyCardParameter>(context)
{
    public override string Name => "activate-monthly-card";
    public override string Description => "Turn on a 30-day supply card for the selected user";

    protected async override Task<HandleResult> ExecuteAsync(ActivateMonthlyCardParameter parameters)
    {
        var user = context.SelectedUser;
        if (user == null)
            return new HandleResult(false, "No user selected");
        if (!int.TryParse(parameters.CardId, out int cardId))
            return new HandleResult(false, "Unknown card");

        string? error = MonthlyCards.Activate(user, cardId);
        if (error != null)
            return new HandleResult(false, error);
        JsonDb.Save();
        return new HandleResult(true, "Card is on");
    }
}
