using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TeamsOllamaBot.Infrastructure;

public class OllamaHealthCheck : IHealthCheck
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public OllamaHealthCheck(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, 
        CancellationToken cancellationToken = default)
    {
        try
        {
            var baseUrl = _configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
            
            using var response = await _httpClient.GetAsync($"{baseUrl}/api/tags", cancellationToken);
            
            if (response.IsSuccessStatusCode)
            {
                return HealthCheckResult.Healthy("Ollama ist erreichbar und antwortet");
            }
            else
            {
                return HealthCheckResult.Unhealthy($"Ollama antwortet mit Status: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Ollama ist nicht erreichbar", ex);
        }
    }
}