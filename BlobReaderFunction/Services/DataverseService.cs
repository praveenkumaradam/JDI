using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace BlobReaderFunction.Services;

/// <summary>
/// Service for creating and managing records in Dataverse using Web API.
/// 
/// API Endpoint Construction:
/// - Resource URL: https://yourorg.crm9.dynamics.com (from DATAVERSE_RESOURCE_URL config)
/// - API Base URL: https://yourorg.crm9.dynamics.com/api/data/v9.2
/// - Entity Endpoint: https://yourorg.crm9.dynamics.com/api/data/v9.2/jdi_documents
/// 
/// Authentication: Uses OAuth 2.0 Bearer token from DataverseAuthHelper
/// </summary>
public class DataverseService
{
    private readonly DataverseAuthHelper _authHelper;
    private readonly ILogger<DataverseService> _logger;
    private readonly HttpClient _httpClient;
    private readonly string _apiBaseUrl;

    /// <summary>
    /// Initializes a new instance of DataverseService
    /// </summary>
    /// <param name="authHelper">Authentication helper for obtaining access tokens</param>
    /// <param name="apiBaseUrl">Dataverse Web API base URL (e.g., https://org.crm9.dynamics.com/api/data/v9.2)</param>
    /// <param name="logger">Logger instance</param>
    /// <param name="httpClient">HTTP client for API requests</param>
    public DataverseService(
        DataverseAuthHelper authHelper,
        string apiBaseUrl,
        ILogger<DataverseService> logger,
        HttpClient httpClient)
    {
        _authHelper = authHelper ?? throw new ArgumentNullException(nameof(authHelper));
        _apiBaseUrl = apiBaseUrl?.TrimEnd('/') ?? throw new ArgumentNullException(nameof(apiBaseUrl));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));

        _logger.LogInformation("DataverseService initialized. API Base URL: {ApiBaseUrl}", _apiBaseUrl);
    }

    /// <summary>
    /// Creates a new jdi_document activity record in Dataverse
    /// </summary>
    /// <param name="subject">Activity subject (file name)</param>
    /// <param name="jdiFilename">Full blob file path</param>
    /// <param name="jdiUrl">SharePoint URL of the uploaded file</param>
    /// <returns>The GUID of the created activity record</returns>
    /// <exception cref="InvalidOperationException">Thrown when record creation fails</exception>
    public async Task<Guid> CreateDocumentActivityAsync(string subject, string jdiFilename, string jdiUrl)
    {
        if (string.IsNullOrWhiteSpace(subject))
            throw new ArgumentException("Subject cannot be null or empty", nameof(subject));
        if (string.IsNullOrWhiteSpace(jdiFilename))
            throw new ArgumentException("JDI filename cannot be null or empty", nameof(jdiFilename));
        if (string.IsNullOrWhiteSpace(jdiUrl))
            throw new ArgumentException("JDI URL cannot be null or empty", nameof(jdiUrl));

        _logger.LogInformation("========== Creating Dataverse jdi_document Activity ==========");
        _logger.LogInformation("Subject: {Subject}", subject);
        _logger.LogInformation("JDI Filename: {JdiFilename}", jdiFilename);
        _logger.LogInformation("JDI URL: {JdiUrl}", jdiUrl);

        try
        {
            // Get access token
            _logger.LogInformation("Obtaining Dataverse access token...");
            var accessToken = await _authHelper.GetAccessTokenAsync();
            _logger.LogInformation("✓ Access token obtained");

            // Prepare API endpoint
            var endpoint = $"{_apiBaseUrl}/jdi_documents";
            _logger.LogInformation("API Endpoint: {Endpoint}", endpoint);

            // Prepare request body
            var requestBody = new
            {
                subject = subject,
                jdi_filename = jdiFilename,
                jdi_url = jdiUrl
            };

            var jsonContent = JsonSerializer.Serialize(requestBody);
            _logger.LogDebug("Request Body: {RequestBody}", jsonContent);

            // Create HTTP request
            var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(jsonContent, Encoding.UTF8, "application/json")
            };

            // Add authorization header
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            
            // Add required Dataverse headers
            request.Headers.Add("OData-MaxVersion", "4.0");
            request.Headers.Add("OData-Version", "4.0");
            request.Headers.Add("Prefer", "return=representation"); // Return created record details

            _logger.LogInformation("Sending POST request to Dataverse...");

            // Send request
            var response = await _httpClient.SendAsync(request);

            // Handle response
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("Dataverse API request failed. Status: {StatusCode}, Response: {Response}",
                    response.StatusCode, errorContent);

                throw new InvalidOperationException(
                    $"Failed to create Dataverse record. Status: {response.StatusCode}, Details: {errorContent}");
            }

            var responseContent = await response.Content.ReadAsStringAsync();
            _logger.LogDebug("Response received: {Response}", responseContent);

            // Parse response to get the activity ID
            var responseJson = JsonSerializer.Deserialize<JsonElement>(responseContent);
            
            // The activity ID is in the "activityid" property for custom activities
            if (responseJson.TryGetProperty("activityid", out var activityIdElement))
            {
                var activityId = Guid.Parse(activityIdElement.GetString()!);
                _logger.LogInformation("✓ jdi_document activity created successfully");
                _logger.LogInformation("  Activity ID: {ActivityId}", activityId);
                _logger.LogInformation("========== Dataverse Record Creation Complete ==========");
                return activityId;
            }

            // Fallback: Try to get ID from OData-EntityId header
            if (response.Headers.Contains("OData-EntityId"))
            {
                var entityIdHeader = response.Headers.GetValues("OData-EntityId").FirstOrDefault();
                if (!string.IsNullOrEmpty(entityIdHeader))
                {
                    // Extract GUID from URL like: [Organization URI]/api/data/v9.2/jdi_documents(guid)
                    var guidStart = entityIdHeader.LastIndexOf('(') + 1;
                    var guidEnd = entityIdHeader.LastIndexOf(')');
                    if (guidStart > 0 && guidEnd > guidStart)
                    {
                        var guidString = entityIdHeader.Substring(guidStart, guidEnd - guidStart);
                        var activityId = Guid.Parse(guidString);
                        _logger.LogInformation("✓ jdi_document activity created successfully (from header)");
                        _logger.LogInformation("  Activity ID: {ActivityId}", activityId);
                        _logger.LogInformation("========== Dataverse Record Creation Complete ==========");
                        return activityId;
                    }
                }
            }

            _logger.LogError("Unable to extract activity ID from response");
            throw new InvalidOperationException("Activity created but unable to retrieve activity ID from response");
        }
        catch (HttpRequestException httpEx)
        {
            _logger.LogError(httpEx, "HTTP error while creating Dataverse record");
            _logger.LogError("========== DATAVERSE RECORD CREATION FAILED ==========");
            _logger.LogError("Network or connectivity issue");
            _logger.LogError("====================================================");
            throw new InvalidOperationException("Network error while creating Dataverse record", httpEx);
        }
        catch (JsonException jsonEx)
        {
            _logger.LogError(jsonEx, "Failed to parse Dataverse API response");
            _logger.LogError("========== DATAVERSE RECORD CREATION FAILED ==========");
            _logger.LogError("Invalid JSON response from Dataverse API");
            _logger.LogError("====================================================");
            throw new InvalidOperationException("Invalid response format from Dataverse API", jsonEx);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            _logger.LogError(ex, "Unexpected error while creating Dataverse record");
            _logger.LogError("========== DATAVERSE RECORD CREATION FAILED ==========");
            _logger.LogError("Error Type: {ErrorType}", ex.GetType().Name);
            _logger.LogError("Error Message: {Message}", ex.Message);
            _logger.LogError("====================================================");
            throw new InvalidOperationException($"Unexpected error creating Dataverse record: {ex.Message}", ex);
        }
    }
}
