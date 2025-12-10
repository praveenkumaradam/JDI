using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace BlobReaderFunction;

public class HealthCheck
{
    private readonly ILogger<HealthCheck> _logger;

    public HealthCheck(ILogger<HealthCheck> logger)
    {
        _logger = logger;
    }

    [Function("HealthCheck")]
    public IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get")] HttpRequest req)
    {
        _logger.LogInformation("Health check called");
        
        var config = new
        {
            Status = "Healthy",
            Timestamp = DateTime.UtcNow,
            EnvironmentVariables = new
            {
                HasBlobConnection = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BLOB_CONNECTION_STRING")),
                HasBlobContainer = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BLOB_CONTAINER_NAME")),
                HasSPSiteUrl = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SP_SITE_URL")),
                HasSPClientId = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SP_CLIENT_ID"))
            }
        };
        
        return new OkObjectResult(config);
    }
}
