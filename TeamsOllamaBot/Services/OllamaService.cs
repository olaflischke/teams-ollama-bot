using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TeamsOllamaBot.Services;

public class OllamaService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OllamaService> _logger;

    public OllamaService(
        HttpClient httpClient, 
        IConfiguration configuration, 
        ILogger<OllamaService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
        
        var timeout = _configuration.GetValue<int>("Ollama:Timeout", 30000);
        _httpClient.Timeout = TimeSpan.FromMilliseconds(timeout);
    }

    public async Task<string> GenerateResponseAsync(string prompt, string? model = null)
    {
        model ??= _configuration["Ollama:DefaultModel"] ?? "llama2";
        
        var request = new
        {
            model = model,
            prompt = prompt,
            stream = false,
            options = new
            {
                temperature = 0.7,
                top_p = 0.9,
                max_tokens = _configuration.GetValue<int>("Ollama:MaxTokens", 2048)
            }
        };

        return await CallOllamaAsync("/api/generate", request, response => 
        {
            var result = JsonSerializer.Deserialize<OllamaGenerateResponse>(response);
            return result?.Response ?? "Keine Antwort erhalten.";
        });
    }

    public async Task<string> ChatWithContextAsync(
        string prompt, 
        string? model = null, 
        List<ChatMessage>? context = null)
    {
        model ??= _configuration["Ollama:DefaultModel"] ?? "llama2";
        
        var request = new
        {
            model = model,
            messages = BuildMessageHistory(prompt, context),
            stream = false,
            options = new
            {
                temperature = 0.7,
                top_p = 0.9,
                max_tokens = _configuration.GetValue<int>("Ollama:MaxTokens", 2048)
            }
        };

        return await CallOllamaAsync("/api/chat", request, response => 
        {
            var result = JsonSerializer.Deserialize<OllamaChatResponse>(response);
            return result?.Message?.Content ?? "Keine Antwort erhalten.";
        });
    }

    public async Task<List<string>> GetAvailableModelsAsync()
    {
        try
        {
            var baseUrl = _configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
            var response = await _httpClient.GetAsync($"{baseUrl}/api/tags");
            
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<OllamaModelsResponse>(json);
                return result?.Models?.Select(m => m.Name).ToList() ?? new List<string>();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler beim Abrufen verfügbarer Modelle");
        }
        
        return new List<string>();
    }

    private async Task<string> CallOllamaAsync<T>(string endpoint, T request, Func<string, string> responseParser)
    {
        try
        {
            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var baseUrl = _configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
            
            _logger.LogInformation("Ollama Request to {BaseUrl}{Endpoint}: {Json}", baseUrl, endpoint, json);
            
            var response = await _httpClient.PostAsync($"{baseUrl}{endpoint}", content);

            if (response.IsSuccessStatusCode)
            {
                var responseJson = await response.Content.ReadAsStringAsync();
                _logger.LogInformation("Ollama Response: {ResponseJson}", responseJson);
                return responseParser(responseJson);
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Ollama returned {StatusCode}: {ErrorContent}", response.StatusCode, errorContent);
                return "Entschuldigung, ich konnte keine Antwort generieren.";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler bei Ollama-Anfrage");
            return "🚫 Verbindung zu Ollama fehlgeschlagen. Ist der Service gestartet?";
        }
    }

    private List<object> BuildMessageHistory(string prompt, List<ChatMessage>? context)
    {
        var messages = new List<object>();
        
        // System prompt hinzufügen
        messages.Add(new { role = "system", content = "Du bist ein hilfreicher Assistent in Microsoft Teams. Antworte freundlich und präzise auf Deutsch." });
        
        if (context != null)
        {
            messages.AddRange(context.Select(msg => new { role = msg.Role, content = msg.Content }));
        }
        
        messages.Add(new { role = "user", content = prompt });
        return messages;
    }
}

public class ChatMessage
{
    public string Role { get; set; } = string.Empty; // "user", "assistant", "system"
    public string Content { get; set; } = string.Empty;
}

public class OllamaGenerateResponse
{
    [JsonPropertyName("response")]
    public string Response { get; set; } = string.Empty;
    
    [JsonPropertyName("done")]
    public bool Done { get; set; }
}

public class OllamaChatResponse
{
    [JsonPropertyName("message")]
    public OllamaMessage Message { get; set; } = new();
}

public class OllamaMessage
{
    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

public class OllamaModelsResponse
{
    [JsonPropertyName("models")]
    public List<OllamaModel> Models { get; set; } = new();
}

public class OllamaModel
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}