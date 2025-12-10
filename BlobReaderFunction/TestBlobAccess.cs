using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using Azure.Storage.Blobs;

namespace BlobReaderFunction;

public class TestBlobAccess
{
    private readonly ILogger<TestBlobAccess> _logger;

    public TestBlobAccess(ILogger<TestBlobAccess> logger)
    {
        _logger = logger;
    }

    [Function("TestBlobAccess")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get")] HttpRequest req)
    {
        _logger.LogInformation("TestBlobAccess triggered");

        try
        {
            var connectionString = Environment.GetEnvironmentVariable("BLOB_CONNECTION_STRING");
            var containerName = Environment.GetEnvironmentVariable("BLOB_CONTAINER_NAME");

            if (string.IsNullOrEmpty(connectionString) || string.IsNullOrEmpty(containerName))
            {
                return new OkObjectResult(new { 
                    status = "Error", 
                    message = "Missing configuration",
                    hasConnection = !string.IsNullOrEmpty(connectionString),
                    hasContainer = !string.IsNullOrEmpty(containerName)
                });
            }

            var blobServiceClient = new BlobServiceClient(connectionString);
            var containerClient = blobServiceClient.GetBlobContainerClient(containerName);

            var blobs = new List<string>();
            await foreach (var blobItem in containerClient.GetBlobsAsync(prefix: "CaseDocs/0770001438/Subpoena/"))
            {
                blobs.Add(blobItem.Name);
                if (blobs.Count >= 5) break; // Only get first 5 for testing
            }

            return new OkObjectResult(new
            {
                status = "Success",
                message = $"Found {blobs.Count} blobs",
                blobs = blobs
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in TestBlobAccess");
            return new OkObjectResult(new
            {
                status = "Error",
                message = ex.Message,
                exceptionType = ex.GetType().Name,
                stackTrace = ex.StackTrace != null ? ex.StackTrace.Substring(0, Math.Min(500, ex.StackTrace.Length)) : null
            });
        }
    }
}
