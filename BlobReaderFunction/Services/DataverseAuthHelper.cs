using BlobReaderFunction.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace BlobReaderFunction.Services;

/// <summary>
/// Handles authentication to Dataverse using Service Principal (OAuth 2.0 Client Credentials Flow).
/// Implements token caching to minimize authentication calls.
/// </summary>
public class DataverseAuthHelper
{
    private readonly DataverseConfig _config;
    private readonly ILogger<DataverseAuthHelper> _logger;
    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;
    
    private const string CacheKey = "DataverseAccessToken";
    private static readonly TimeSpan TokenCacheDuration = TimeSpan.FromMinutes(55);

    /// <summary>
    /// Initializes a new instance of the DataverseAuthHelper
    /// </summary>
    /// <param name="config">Dataverse configuration settings</param>
    /// <param name="logger">Logger instance</param>
    /// <param name="httpClient">HTTP client for token requests</param>
    /// <param name="cache">Memory cache for token storage</param>
    public DataverseAuthHelper(
        DataverseConfig config,
        ILogger<DataverseAuthHelper> logger,
        HttpClient httpClient,
        IMemoryCache cache)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));

        _logger.LogInformation("DataverseAuthHelper initialized. Resource URL: {ResourceUrl}", _config.ResourceUrl);
    }

    /// <summary>
    /// Gets an access token for Dataverse API calls.
    /// Returns cached token if available and valid, otherwise acquires a new token.
    /// </summary>
    /// <returns>Valid access token string</returns>
    /// <exception cref="InvalidOperationException">Thrown when authentication fails</exception>
    public async Task<string> GetAccessTokenAsync()
    {
        // Check cache first to avoid unnecessary token requests
        if (_cache.TryGetValue(CacheKey, out string? cachedToken) && !string.IsNullOrEmpty(cachedToken))
        {
            _logger.LogDebug("Using cached Dataverse access token");
            return cachedToken;
        }

        _logger.LogInformation("========== Acquiring Dataverse Access Token ==========");
        _logger.LogInformation("Authentication Method: Service Principal (Client Credentials Flow)");
        _logger.LogInformation("TenantId: {TenantId}", _config.TenantId);
        _logger.LogInformation("ClientId: {ClientId}", _config.ClientId);
        _logger.LogInformation("Resource URL: {ResourceUrl}", _config.ResourceUrl);

        try
        {
            string tokenUrl = $"https://login.microsoftonline.com/{_config.TenantId}/oauth2/v2.0/token";
            _logger.LogInformation("Token endpoint: {TokenUrl}", tokenUrl);

            var requestBody = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("client_id", _config.ClientId),
                new KeyValuePair<string, string>("client_secret", _config.ClientSecret),
                new KeyValuePair<string, string>("scope", $"{_config.ResourceUrl}/.default"),
                new KeyValuePair<string, string>("grant_type", "client_credentials")
            });

            _logger.LogInformation("Sending token request to Microsoft identity platform...");
            var response = await _httpClient.PostAsync(tokenUrl, requestBody);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("Failed to get access token. Status: {StatusCode}, Response: {Response}",
                    response.StatusCode, errorContent);
                throw new InvalidOperationException(
                    $"Failed to acquire Dataverse access token. Status: {response.StatusCode}, Details: {errorContent}");
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            _logger.LogDebug("Token response received successfully");

            var tokenResponse = JsonSerializer.Deserialize<JsonElement>(responseBody);
            string accessToken = tokenResponse.GetProperty("access_token").GetString()
                ?? throw new InvalidOperationException("Access token not found in response");

            // Cache token for 55 minutes (Azure AD tokens expire in 60 minutes by default)
            _cache.Set(CacheKey, accessToken, TokenCacheDuration);
            _logger.LogInformation("✓ Access token acquired and cached for {Minutes} minutes", TokenCacheDuration.TotalMinutes);
            _logger.LogInformation("========== Dataverse Authentication Complete ==========");

            return accessToken;
        }
        catch (HttpRequestException httpEx)
        {
            _logger.LogError(httpEx, "HTTP error while acquiring Dataverse access token");
            throw new InvalidOperationException("Network error while authenticating to Dataverse", httpEx);
        }
        catch (JsonException jsonEx)
        {
            _logger.LogError(jsonEx, "Failed to parse token response from identity platform");
            throw new InvalidOperationException("Invalid token response format from identity platform", jsonEx);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while acquiring Dataverse access token");
            _logger.LogError("========== DATAVERSE AUTHENTICATION FAILED ==========");
            _logger.LogError("Possible causes:");
            _logger.LogError("  1. Invalid ClientId or ClientSecret");
            _logger.LogError("  2. Incorrect TenantId");
            _logger.LogError("  3. Service Principal not granted permissions to Dataverse");
            _logger.LogError("  4. Incorrect Resource URL");
            _logger.LogError("  5. Network connectivity issues");
            _logger.LogError("=====================================================");
            throw;
        }
    }
}
