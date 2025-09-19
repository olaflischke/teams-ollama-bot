using Microsoft.Bot.Builder;
using Microsoft.Bot.Builder.Teams;
using Microsoft.Bot.Schema;
using Microsoft.Extensions.Caching.Memory;
using TeamsOllamaBot.Services;

namespace TeamsOllamaBot.Bots;

public class OllamaTeamsBot : TeamsActivityHandler
{
    private readonly OllamaService _ollamaService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<OllamaTeamsBot> _logger;

    public OllamaTeamsBot(
        OllamaService ollamaService, 
        IMemoryCache cache, 
        ILogger<OllamaTeamsBot> logger)
    {
        _ollamaService = ollamaService;
        _cache = cache;
        _logger = logger;
    }

    protected override async Task OnMessageActivityAsync(
        ITurnContext<IMessageActivity> turnContext, 
        CancellationToken cancellationToken)
    {
        var userMessage = turnContext.Activity.Text?.Trim() ?? string.Empty;
        var userId = turnContext.Activity.From.Id;

        _logger.LogInformation("Nachricht von {UserId}: {Message}", userId, userMessage);

        // Commands verarbeiten
        if (userMessage.StartsWith("/"))
        {
            await HandleCommandAsync(turnContext, userMessage, cancellationToken);
            return;
        }

        // Leere Nachrichten ignorieren
        if (string.IsNullOrWhiteSpace(userMessage))
        {
            await turnContext.SendActivityAsync(
                MessageFactory.Text("👋 Hallo! Schreiben Sie mir eine Nachricht oder verwenden Sie /help für Befehle."), 
                cancellationToken);
            return;
        }

        // Typing indicator anzeigen
        await turnContext.SendActivityAsync(
            new Activity { Type = ActivityTypes.Typing }, 
            cancellationToken);

        // Kontext aus Cache laden
        var context = GetUserContext(userId);

        try
        {
            var response = await _ollamaService.ChatWithContextAsync(userMessage, context: context);

            // Kontext aktualisieren
            UpdateUserContext(userId, userMessage, response);

            await turnContext.SendActivityAsync(
                MessageFactory.Text(response), 
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler bei der Nachrichtenverarbeitung");
            await turnContext.SendActivityAsync(
                MessageFactory.Text("🚫 Entschuldigung, es gab einen Fehler. Bitte versuchen Sie es erneut."), 
                cancellationToken);
        }
    }

    protected override async Task OnMembersAddedAsync(
        IList<ChannelAccount> membersAdded, 
        ITurnContext<IConversationUpdateActivity> turnContext, 
        CancellationToken cancellationToken)
    {
        var welcomeCard = CreateWelcomeCard();
        var attachment = MessageFactory.Attachment(new Attachment
        {
            ContentType = "application/vnd.microsoft.card.adaptive",
            Content = welcomeCard
        });

        foreach (var member in membersAdded)
        {
            if (member.Id != turnContext.Activity.Recipient.Id)
            {
                await turnContext.SendActivityAsync(attachment, cancellationToken);
            }
        }
    }

    private async Task HandleCommandAsync(
        ITurnContext<IMessageActivity> turnContext, 
        string command, 
        CancellationToken cancellationToken)
    {
        var cmd = command.ToLower().Split(' ')[0];
        
        switch (cmd)
        {
            case "/models":
                await HandleModelsCommandAsync(turnContext, cancellationToken);
                break;

            case "/clear":
                ClearUserContext(turnContext.Activity.From.Id);
                await turnContext.SendActivityAsync(
                    MessageFactory.Text("🗑️ Gesprächskontext wurde gelöscht."), 
                    cancellationToken);
                break;

            case "/help":
                await ShowHelpAsync(turnContext, cancellationToken);
                break;

            case "/status":
                await ShowStatusAsync(turnContext, cancellationToken);
                break;

            default:
                await turnContext.SendActivityAsync(
                    MessageFactory.Text($"❓ Unbekannter Befehl: {cmd}. Verwenden Sie /help für verfügbare Befehle."), 
                    cancellationToken);
                break;
        }
    }

    private async Task HandleModelsCommandAsync(
        ITurnContext<IMessageActivity> turnContext, 
        CancellationToken cancellationToken)
    {
        try
        {
            var models = await _ollamaService.GetAvailableModelsAsync();
            
            if (models.Count != 0)
            {
                var modelList = string.Join("\n• ", models);
                await turnContext.SendActivityAsync(
                    MessageFactory.Text($"📋 **Verfügbare Ollama-Modelle:**\n• {modelList}"), 
                    cancellationToken);
            }
            else
            {
                await turnContext.SendActivityAsync(
                    MessageFactory.Text("⚠️ Keine Ollama-Modelle gefunden. Ist Ollama gestartet?"), 
                    cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler beim Abrufen der Modelle");
            await turnContext.SendActivityAsync(
                MessageFactory.Text("❌ Fehler beim Abrufen der Modelle. Bitte prüfen Sie die Ollama-Verbindung."), 
                cancellationToken);
        }
    }

    private async Task ShowHelpAsync(ITurnContext<IMessageActivity> turnContext, CancellationToken cancellationToken)
    {
        var helpCard = CreateHelpCard();
        var attachment = MessageFactory.Attachment(new Attachment
        {
            ContentType = "application/vnd.microsoft.card.adaptive",
            Content = helpCard
        });

        await turnContext.SendActivityAsync(attachment, cancellationToken);
    }

    private async Task ShowStatusAsync(ITurnContext<IMessageActivity> turnContext, CancellationToken cancellationToken)
    {
        try
        {
            var models = await _ollamaService.GetAvailableModelsAsync();
            var status = models.Count != 0 ? "🟢 Online" : "🔴 Offline";
            var modelCount = models.Count;
            
            await turnContext.SendActivityAsync(
                MessageFactory.Text($"**Ollama Status:** {status}\n**Verfügbare Modelle:** {modelCount}"), 
                cancellationToken);
        }
        catch
        {
            await turnContext.SendActivityAsync(
                MessageFactory.Text("**Ollama Status:** 🔴 Nicht erreichbar"), 
                cancellationToken);
        }
    }

    private object CreateWelcomeCard()
    {
        return new
        {
            type = "AdaptiveCard",
            version = "1.2",
            body = new object[]
            {
                new
                {
                    type = "TextBlock",
                    text = "🤖 Willkommen zum Ollama Bot!",
                    size = "Large",
                    weight = "Bolder",
                    color = "Accent"
                },
                new
                {
                    type = "TextBlock",
                    text = "Ich bin Ihr KI-Assistent, der mit Ollama läuft."
                },
                new
                {
                    type = "TextBlock",
                    text = "💡 **So können Sie mich nutzen:**"
                },
                new
                {
                    type = "TextBlock",
                    text = "• Stellen Sie mir direkt Fragen"
                },
                new
                {
                    type = "TextBlock",
                    text = "• Verwenden Sie /help für alle Befehle"
                },
                new
                {
                    type = "TextBlock",
                    text = "• Ich behalte unseren Gesprächskontext bei"
                }
            },
            actions = new object[]
            {
                new
                {
                    type = "Action.Submit",
                    title = "Verfügbare Modelle anzeigen",
                    data = "/models"
                }
            }
        };
    }

    private object CreateHelpCard()
    {
        return new
        {
            type = "AdaptiveCard",
            version = "1.2",
            body = new object[]
            {
                new
                {
                    type = "TextBlock",
                    text = "🆘 Verfügbare Befehle",
                    size = "Large",
                    weight = "Bolder"
                },
                new
                {
                    type = "FactSet",
                    facts = new object[]
                    {
                        new { title = "/help", value = "Zeigt diese Hilfe" },
                        new { title = "/models", value = "Listet verfügbare Ollama-Modelle" },
                        new { title = "/clear", value = "Löscht den Gesprächskontext" },
                        new { title = "/status", value = "Zeigt Ollama-Status" }
                    }
                },
                new
                {
                    type = "TextBlock",
                    text = "💬 **Normale Nutzung:**"
                },
                new
                {
                    type = "TextBlock",
                    text = "Schreiben Sie mir einfach eine Nachricht und ich antworte mit Hilfe von Ollama!"
                }
            }
        };
    }

    private List<ChatMessage> GetUserContext(string userId)
    {
        return _cache.Get<List<ChatMessage>>($"context_{userId}") ?? new List<ChatMessage>();
    }

    private void UpdateUserContext(string userId, string userMessage, string botResponse)
    {
        var context = GetUserContext(userId);
        context.Add(new ChatMessage { Role = "user", Content = userMessage });
        context.Add(new ChatMessage { Role = "assistant", Content = botResponse });

        // Nur letzte 10 Nachrichten behalten (20 Einträge = 10 Hin und Her)
        if (context.Count > 20)
        {
            context = context.Skip(context.Count - 20).ToList();
        }

        _cache.Set($"context_{userId}", context, TimeSpan.FromHours(2));
    }

    private void ClearUserContext(string userId)
    {
        _cache.Remove($"context_{userId}");
    }
}