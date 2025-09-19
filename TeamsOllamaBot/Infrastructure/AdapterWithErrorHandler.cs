using Microsoft.Bot.Builder.Integration.AspNet.Core;
using Microsoft.Bot.Builder.TraceExtensions;
using Microsoft.Bot.Connector.Authentication;
using Microsoft.Bot.Schema;

namespace TeamsOllamaBot.Infrastructure;

public class AdapterWithErrorHandler : CloudAdapter
{
    public AdapterWithErrorHandler(
        BotFrameworkAuthentication auth, 
        ILogger<AdapterWithErrorHandler> logger)
        : base(auth, logger)
    {
        OnTurnError = async (turnContext, exception) =>
        {
            // Log any leaked exception from the application.
            logger.LogError(exception, "Exception caught : {exception.Message}", exception.Message);

            // Send a message to the user
            await turnContext.SendActivityAsync("🚫 Entschuldigung, es ist ein Fehler aufgetreten.");

            // Send a trace activity, which will be displayed in the Bot Framework Emulator
            await turnContext.TraceActivityAsync(
                "OnTurnError Trace", 
                exception.Message, 
                "https://www.botframework.com/schemas/error", 
                "TurnError");
        };
    }
}