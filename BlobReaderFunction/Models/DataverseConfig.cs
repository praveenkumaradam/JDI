namespace BlobReaderFunction.Models;

/// <summary>
/// Configuration settings for Dataverse connection
/// </summary>
public class DataverseConfig
{
    /// <summary>
    /// Azure AD Tenant ID
    /// </summary>
    public string TenantId { get; set; } = string.Empty;

    /// <summary>
    /// Azure AD App Registration Client ID
    /// </summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>
    /// Azure AD App Registration Client Secret
    /// </summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// Dataverse environment URL (e.g., https://yourorg.crm.dynamics.com)
    /// </summary>
    public string ResourceUrl { get; set; } = string.Empty;

    /// <summary>
    /// Validates that all required configuration properties are set
    /// </summary>
    /// <returns>Tuple containing validation result and error message if invalid</returns>
    public (bool IsValid, string ErrorMessage) Validate()
    {
        if (string.IsNullOrWhiteSpace(TenantId))
            return (false, "TenantId is required");

        if (string.IsNullOrWhiteSpace(ClientId))
            return (false, "ClientId is required");

        if (string.IsNullOrWhiteSpace(ClientSecret))
            return (false, "ClientSecret is required");

        if (string.IsNullOrWhiteSpace(ResourceUrl))
            return (false, "ResourceUrl is required");

        // Validate Resource URL format
        if (!Uri.TryCreate(ResourceUrl, UriKind.Absolute, out var uri) || 
            (uri.Scheme != "https" && uri.Scheme != "http"))
            return (false, "ResourceUrl must be a valid HTTPS URL (e.g., https://yourorg.crm.dynamics.com)");

        return (true, string.Empty);
    }

    /// <summary>
    /// Creates a DataverseConfig from environment variables
    /// </summary>
    public static DataverseConfig FromEnvironmentVariables()
    {
        return new DataverseConfig
        {
            TenantId = Environment.GetEnvironmentVariable("DATAVERSE_TENANT_ID") 
                ?? Environment.GetEnvironmentVariable("Dataverse__TenantId") 
                ?? string.Empty,
            ClientId = Environment.GetEnvironmentVariable("DATAVERSE_CLIENT_ID") 
                ?? Environment.GetEnvironmentVariable("Dataverse__ClientId") 
                ?? string.Empty,
            ClientSecret = Environment.GetEnvironmentVariable("DATAVERSE_CLIENT_SECRET") 
                ?? Environment.GetEnvironmentVariable("Dataverse__ClientSecret") 
                ?? string.Empty,
            ResourceUrl = Environment.GetEnvironmentVariable("DATAVERSE_RESOURCE_URL") 
                ?? Environment.GetEnvironmentVariable("Dataverse__ResourceUrl") 
                ?? string.Empty
        };
    }
}
