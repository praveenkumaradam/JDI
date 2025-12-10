using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using BlobReaderFunction.Models;
using BlobReaderFunction.Services;
using Microsoft.Graph;
using Azure.Identity;
using Azure.Storage.Blobs;

namespace BlobReaderFunction;

/// <summary>
/// Azure Function to process a single blob file
/// </summary>
public class ProcessBlobFiles
{
    private readonly ILogger<ProcessBlobFiles> _logger;
    private readonly ILoggerFactory _loggerFactory;

    public ProcessBlobFiles(ILogger<ProcessBlobFiles> logger, ILoggerFactory loggerFactory)
    {
        _logger = logger;
        _loggerFactory = loggerFactory;
    }

    [Function("ProcessBlobFiles")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post")] HttpRequest req)
    {
        _logger.LogInformation("ProcessBlobFiles function triggered via HTTP POST");

        try
        {
            // Read configuration from environment variables
            string? connectionString = Environment.GetEnvironmentVariable("BLOB_CONNECTION_STRING") 
                ?? Environment.GetEnvironmentVariable("AzureBlobStorage__ConnectionString");
            string? containerName = Environment.GetEnvironmentVariable("BLOB_CONTAINER_NAME")
                ?? Environment.GetEnvironmentVariable("AzureBlobStorage__ContainerName");

            _logger.LogInformation("Configuration loaded. Container: {ContainerName}", containerName ?? "NULL");

            // Validate configuration
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                _logger.LogError("Missing configuration: AzureBlobStorage__ConnectionString");
                return new BadRequestObjectResult(new BlobResponse
                {
                    Status = "Error",
                    Message = "Configuration error: Connection string not found in environment variables",
                    FolderPath = string.Empty,
                    FilesCount = 0
                });
            }

            if (string.IsNullOrWhiteSpace(containerName))
            {
                _logger.LogError("Missing configuration: AzureBlobStorage__ContainerName");
                return new BadRequestObjectResult(new BlobResponse
                {
                    Status = "Error",
                    Message = "Configuration error: Container name not found in environment variables",
                    FolderPath = string.Empty,
                    FilesCount = 0
                });
            }

            // Read request body
            string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
            _logger.LogInformation("Request body received: {RequestBody}", requestBody);

            // Parse request
            JsonDocument? jsonDoc = null;
            string? blobFilePath = null;

            try
            {
                jsonDoc = JsonDocument.Parse(requestBody);
                if (jsonDoc.RootElement.TryGetProperty("blobFilePath", out JsonElement filePathElement))
                {
                    blobFilePath = filePathElement.GetString();
                }
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Invalid JSON in request body");
                return new BadRequestObjectResult(new BlobResponse
                {
                    Status = "Error",
                    Message = "Invalid JSON format in request body",
                    FolderPath = string.Empty,
                    FilesCount = 0
                });
            }

            // Validate blobFilePath parameter
            if (string.IsNullOrWhiteSpace(blobFilePath))
            {
                _logger.LogWarning("Missing or empty parameter: blobFilePath");
                return new BadRequestObjectResult(new BlobResponse
                {
                    Status = "Error",
                    Message = "Missing required parameter: blobFilePath (e.g., 'CaseDocs/0770001438/Subpoena/document.pdf')",
                    FolderPath = string.Empty,
                    FilesCount = 0
                });
            }

            _logger.LogInformation("Processing file: {BlobFilePath}", blobFilePath);

            // Read SharePoint configuration
            string? spSiteUrl = Environment.GetEnvironmentVariable("SP_SITE_URL")
                ?? Environment.GetEnvironmentVariable("SharePoint__SiteUrl");
            string? spDocLibrary = Environment.GetEnvironmentVariable("SP_DOCUMENT_LIBRARY")
                ?? Environment.GetEnvironmentVariable("SharePoint__DocumentLibrary");
            string? spClientId = Environment.GetEnvironmentVariable("SP_CLIENT_ID")
                ?? Environment.GetEnvironmentVariable("SharePoint__ClientId");
            string? spClientSecret = Environment.GetEnvironmentVariable("SP_CLIENT_SECRET")
                ?? Environment.GetEnvironmentVariable("SharePoint__ClientSecret");
            string? spTenantId = Environment.GetEnvironmentVariable("SP_TENANT_ID")
                ?? Environment.GetEnvironmentVariable("SharePoint__TenantId");

            _logger.LogInformation("SharePoint configuration loaded. Site: {SiteUrl}, Library: {DocumentLibrary}, ClientId: {ClientId}", 
                spSiteUrl ?? "NULL", spDocLibrary ?? "NULL", spClientId ?? "NULL");

            // Validate SharePoint configuration
            if (string.IsNullOrWhiteSpace(spSiteUrl) || string.IsNullOrWhiteSpace(spDocLibrary) ||
                string.IsNullOrWhiteSpace(spClientId) || string.IsNullOrWhiteSpace(spClientSecret) ||
                string.IsNullOrWhiteSpace(spTenantId))
            {
                _logger.LogError("Missing SharePoint configuration in environment variables");
                return new BadRequestObjectResult(new BlobResponse
                {
                    Status = "Error",
                    Message = "SharePoint configuration error: Missing required configuration in environment variables",
                    FolderPath = blobFilePath,
                    FilesCount = 0,
                    FilesProcessed = 0,
                    FilesFailed = 0
                });
            }

            // Read and validate Dataverse configuration
            var dataverseConfig = DataverseConfig.FromEnvironmentVariables();
            _logger.LogInformation("Dataverse configuration loaded. Resource URL: {ResourceUrl}, ClientId: {ClientId}", 
                dataverseConfig.ResourceUrl, dataverseConfig.ClientId);

            var (isValid, errorMessage) = dataverseConfig.Validate();
            if (!isValid)
            {
                _logger.LogError("Missing or invalid Dataverse configuration: {Error}", errorMessage);
                return new BadRequestObjectResult(new BlobResponse
                {
                    Status = "Error",
                    Message = $"Dataverse configuration error: {errorMessage}",
                    FolderPath = blobFilePath,
                    FilesCount = 0,
                    FilesProcessed = 0,
                    FilesFailed = 0
                });
            }

            _logger.LogInformation("✓ All configurations validated successfully (Blob Storage, SharePoint, Dataverse)");

            // Create Blob Storage service and retrieve files
            var blobServiceLogger = _loggerFactory.CreateLogger<BlobStorageService>();
            var blobService = new BlobStorageService(connectionString, containerName, blobServiceLogger);

            // Verify the blob file exists
            _logger.LogInformation("Checking if blob file exists: {BlobFilePath}", blobFilePath);
            
            var containerClient = new BlobContainerClient(connectionString, containerName);
            var blobClient = containerClient.GetBlobClient(blobFilePath);
            
            if (!await blobClient.ExistsAsync())
            {
                _logger.LogWarning("Blob file not found: {BlobFilePath}", blobFilePath);
                return new BadRequestObjectResult(new BlobResponse
                {
                    Status = "Error",
                    Message = $"File not found in blob storage: {blobFilePath}",
                    FolderPath = blobFilePath,
                    FilesCount = 0,
                    FilesProcessed = 0,
                    FilesFailed = 0
                });
            }

            _logger.LogInformation("✓ Blob file exists: {BlobFilePath}", blobFilePath);

            // Extract folder path and file name from the blob file path
            var fileName = Path.GetFileName(blobFilePath);
            var folderPath = Path.GetDirectoryName(blobFilePath)?.Replace("\\", "/") ?? string.Empty;
            
            _logger.LogInformation("File name: {FileName}", fileName);
            _logger.LogInformation("Folder path: {FolderPath}", string.IsNullOrWhiteSpace(folderPath) ? "[root]" : folderPath);

            // Process single file
            _logger.LogInformation("Starting file copy to SharePoint");
            
            int filesProcessed = 0;
            int filesFailed = 0;
            var successFiles = new List<FileProcessingResult>();
            var failedFiles = new List<FileProcessingResult>();

            // Initialize SharePoint service
            SharePointService sharePointService;
            try
            {
                _logger.LogInformation("---------- Initializing SharePoint Service ----------");
                var spLogger = _loggerFactory.CreateLogger<SharePointService>();
                
                // Initialize Graph Client with Service Principal
                var (graphClient, siteId, driveId) = await InitializeGraphClientAsync(
                    spSiteUrl, spDocLibrary, spClientId, spClientSecret, spTenantId);
                
                sharePointService = new SharePointService(graphClient, siteId, driveId, spLogger);
                _logger.LogInformation("✓ SharePoint service ready for file operations");
                _logger.LogInformation("------------------------------------------------------");
            }
            catch (Exception initEx)
            {
                _logger.LogError(initEx, "FAILED to initialize SharePoint service");
                return new ObjectResult(new BlobResponse
                {
                    Status = "Error",
                    Message = $"SharePoint initialization failed: {initEx.Message}",
                    FolderPath = blobFilePath,
                    FilesCount = 1,
                    FilesProcessed = 0,
                    FilesFailed = 1
                })
                {
                    StatusCode = StatusCodes.Status500InternalServerError
                };
            }

            // Process the single file
            _logger.LogInformation("Processing file: {FilePath}", blobFilePath);
            
            try
            {
                // Download file from Blob Storage to memory stream
                _logger.LogInformation("Downloading file from blob storage...");
                using var memoryStream = new MemoryStream();
                await blobClient.DownloadToAsync(memoryStream);
                memoryStream.Position = 0;

                var sizeKB = memoryStream.Length / 1024.0;
                _logger.LogInformation("✓ Downloaded from blob storage ({SizeKB:F2} KB)", sizeKB);

                // Ensure folder structure exists in SharePoint
                if (!string.IsNullOrWhiteSpace(folderPath))
                {
                    _logger.LogInformation("Creating folder structure in SharePoint: {FolderPath}", folderPath);
                    await sharePointService.EnsureFolderPathAsync(folderPath);
                }

                // Upload file to SharePoint (overwrite if exists)
                _logger.LogInformation("Uploading file to SharePoint...");
                var sharePointUrl = await sharePointService.UploadFileAsync(folderPath, fileName, memoryStream, overwrite: true);

                filesProcessed = 1;
                _logger.LogInformation("✓ File uploaded successfully: {FileName}", fileName);
                if (!string.IsNullOrEmpty(sharePointUrl))
                {
                    _logger.LogInformation("  SharePoint URL: {SharePointUrl}", sharePointUrl);
                }

                // Create Dataverse record after successful SharePoint upload
                string? dataverseRecordId = null;
                string dataverseStatus = "Not Created";

                try
                {
                    _logger.LogInformation("Creating Dataverse jdi_document record...");
                    
                    // Initialize Dataverse service
                    var dvLogger = _loggerFactory.CreateLogger<DataverseService>();
                    var dvAuthLogger = _loggerFactory.CreateLogger<DataverseAuthHelper>();
                    var dvHttpClient = new HttpClient();
                    var memoryCache = new Microsoft.Extensions.Caching.Memory.MemoryCache(
                        new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions());
                    
                    var dataverseAuthHelper = new DataverseAuthHelper(
                        dataverseConfig,
                        dvAuthLogger,
                        dvHttpClient,
                        memoryCache);
                    
                    var dataverseService = new DataverseService(
                        dataverseAuthHelper,
                        dataverseConfig.ResourceUrl + "/api/data/v9.2",
                        dvLogger,
                        dvHttpClient);

                    // Create activity record with three fields
                    var activityId = await dataverseService.CreateDocumentActivityAsync(
                        subject: fileName,
                        jdiFilename: blobFilePath,
                        jdiUrl: sharePointUrl ?? string.Empty);

                    dataverseRecordId = activityId.ToString();
                    dataverseStatus = "Created";
                    _logger.LogInformation("✓ Dataverse record created: {RecordId}", dataverseRecordId);
                }
                catch (Exception dvEx)
                {
                    // Option B: Fail entire operation if Dataverse creation fails
                    _logger.LogError(dvEx, "❌ Failed to create Dataverse record after successful SharePoint upload");
                    _logger.LogWarning("⚠️  File exists in SharePoint but not in Dataverse: {SharePointUrl}", sharePointUrl);
                    
                    throw new InvalidOperationException(
                        $"SharePoint upload succeeded but Dataverse record creation failed: {dvEx.Message}. " +
                        $"File is available at: {sharePointUrl}", 
                        dvEx);
                }
                
                successFiles.Add(new FileProcessingResult
                {
                    FileName = blobFilePath,
                    Status = "Success",
                    SharePointUrl = sharePointUrl,
                    DataverseRecordId = dataverseRecordId,
                    DataverseStatus = dataverseStatus
                });
            }
            catch (Azure.Identity.AuthenticationFailedException authEx)
            {
                filesFailed = 1;
                var errorMsg = $"Authentication Failed: {authEx.Message}";
                _logger.LogError(authEx, "❌ Authentication error: {FilePath}", blobFilePath);
                failedFiles.Add(new FileProcessingResult
                {
                    FileName = blobFilePath,
                    Status = "Failed - Authentication Error",
                    ErrorMessage = errorMsg
                });
            }
            catch (Microsoft.Graph.Models.ODataErrors.ODataError graphEx)
            {
                filesFailed = 1;
                var errorMsg = $"Graph API Error [{graphEx.Error?.Code}]: {graphEx.Error?.Message}";
                _logger.LogError(graphEx, "❌ Graph API error: {FilePath}", blobFilePath);
                failedFiles.Add(new FileProcessingResult
                {
                    FileName = blobFilePath,
                    Status = "Failed - Graph API Error",
                    ErrorMessage = errorMsg
                });
            }
            catch (Exception ex)
            {
                filesFailed = 1;
                var errorMsg = $"{ex.GetType().Name}: {ex.Message}";
                _logger.LogError(ex, "❌ Failed to copy: {FilePath}", blobFilePath);
                failedFiles.Add(new FileProcessingResult
                {
                    FileName = blobFilePath,
                    Status = "Failed",
                    ErrorMessage = errorMsg
                });
            }

            // Build response
            var response = new BlobResponse
            {
                Status = filesFailed == 0 ? "Success" : "Error",
                Message = filesFailed == 0
                    ? $"Successfully copied file to SharePoint and created Dataverse record"
                    : $"Failed to process file",
                FolderPath = blobFilePath,
                FilesCount = 1,
                FilesProcessed = filesProcessed,
                FilesFailed = filesFailed,
                SuccessfulFiles = successFiles,
                FailedFiles = failedFiles
            };

            _logger.LogInformation(
                "File processing completed. Status: {Status}, Processed: {Processed}, Failed: {Failed}",
                response.Status, response.FilesProcessed, response.FilesFailed);

            return new OkObjectResult(response);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Container or configuration error");
            return new BadRequestObjectResult(new BlobResponse
            {
                Status = "Error",
                Message = $"Container error: {ex.Message}",
                FolderPath = string.Empty,
                FilesCount = 0
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error processing blob files");
            return new ObjectResult(new BlobResponse
            {
                Status = "Error",
                Message = $"An unexpected error occurred: {ex.Message}",
                FolderPath = string.Empty,
                FilesCount = 0
            })
            {
                StatusCode = StatusCodes.Status500InternalServerError
            };
        }
    }

    /// <summary>
    /// Initializes Microsoft Graph client and retrieves Site ID and Drive ID
    /// </summary>
    private async Task<(GraphServiceClient graphClient, string siteId, string driveId)> InitializeGraphClientAsync(
        string siteUrl, string documentLibrary, string clientId, string clientSecret, string tenantId)
    {
        try
        {
            _logger.LogInformation("========== Starting SharePoint Authentication ==========");
            _logger.LogInformation("Authentication Method: Service Principal (Client Credentials Flow)");
            _logger.LogInformation("TenantId: {TenantId}", tenantId);
            _logger.LogInformation("ClientId: {ClientId}", clientId);
            _logger.LogInformation("Site URL: {SiteUrl}", siteUrl);
            _logger.LogInformation("Document Library: {DocumentLibrary}", documentLibrary);

            // Create credential using Service Principal (Client Credentials)
            // Use Azure Public Cloud authority for SharePoint Online
            _logger.LogInformation("Creating ClientSecretCredential for Azure Public Cloud (SharePoint)...");
            var credentialOptions = new ClientSecretCredentialOptions
            {
                AuthorityHost = AzureAuthorityHosts.AzurePublicCloud
            };
            var credential = new ClientSecretCredential(
                tenantId,
                clientId,
                clientSecret,
                credentialOptions
            );
            _logger.LogInformation("ClientSecretCredential created successfully for Azure Public Cloud");

            // Create Graph client
            _logger.LogInformation("Creating GraphServiceClient...");
            var graphClient = new GraphServiceClient(credential);
            _logger.LogInformation("GraphServiceClient created successfully");

            // Parse site URL to get host and site path
            // Example: https://justicedigitalinnovations.sharepoint.com/sites/JDISJCDADataMigration
            // → Host: justicedigitalinnovations.sharepoint.com
            // → Site Path: /sites/JDISJCDADataMigration
            _logger.LogInformation("Parsing SharePoint site URL...");
            var uri = new Uri(siteUrl);
            var host = uri.Host;
            var sitePath = uri.PathAndQuery.TrimEnd('/');
            _logger.LogInformation("Site URL parsed - Host: {Host}, SitePath: {SitePath}", host, sitePath);

            // Get site ID
            _logger.LogInformation("Retrieving SharePoint site information via Graph API...");
            _logger.LogInformation("API Call: GET /sites/{0}:{1}", host, sitePath);
            
            var site = await graphClient.Sites[$"{host}:{sitePath}"].GetAsync();
            
            if (site == null || string.IsNullOrEmpty(site.Id))
            {
                _logger.LogError("Failed to retrieve site information. Site response is null or missing ID.");
                throw new InvalidOperationException("Unable to retrieve SharePoint site information");
            }
            
            var siteId = site.Id;
            _logger.LogInformation("✓ Site retrieved successfully");
            _logger.LogInformation("  - SiteId: {SiteId}", siteId);
            _logger.LogInformation("  - Site Name: {SiteName}", site.DisplayName ?? "N/A");
            _logger.LogInformation("  - Web URL: {WebUrl}", site.WebUrl ?? "N/A");

            // Get drive (document library) ID by name
            _logger.LogInformation("Retrieving document libraries (drives) for site...");
            _logger.LogInformation("API Call: GET /sites/{0}/drives", siteId);
            
            var drives = await graphClient.Sites[siteId].Drives.GetAsync();
            
            if (drives == null || drives.Value == null || !drives.Value.Any())
            {
                _logger.LogError("No drives found in the site. Site may not have any document libraries.");
                throw new InvalidOperationException("No document libraries found in SharePoint site");
            }
            
            _logger.LogInformation("Found {Count} drive(s) in site:", drives.Value.Count);
            foreach (var d in drives.Value)
            {
                _logger.LogInformation("  - Drive: '{Name}' (ID: {Id})", d.Name ?? "Unnamed", d.Id ?? "No ID");
            }
            
            var drive = drives.Value.FirstOrDefault(d => 
                d.Name != null && d.Name.Equals(documentLibrary, StringComparison.OrdinalIgnoreCase));

            if (drive == null)
            {
                _logger.LogError("Document library '{DocumentLibrary}' not found in site", documentLibrary);
                _logger.LogError("Available libraries: {Libraries}", 
                    string.Join(", ", drives.Value.Select(d => $"'{d.Name}'")));
                throw new InvalidOperationException(
                    $"Document library '{documentLibrary}' not found in site. " +
                    $"Available: {string.Join(", ", drives.Value.Select(d => $"'{d.Name}'"))}");
            }

            var driveId = drive.Id!;
            _logger.LogInformation("✓ Document library found successfully");
            _logger.LogInformation("  - DriveId: {DriveId}", driveId);
            _logger.LogInformation("  - Drive Name: {DriveName}", drive.Name);
            _logger.LogInformation("  - Drive Type: {DriveType}", drive.DriveType ?? "N/A");

            _logger.LogInformation("========== SharePoint Authentication Complete ==========");
            _logger.LogInformation("Ready to process files from Blob Storage to SharePoint");

            return (graphClient, siteId, driveId);
        }
        catch (Azure.Identity.AuthenticationFailedException authEx)
        {
            _logger.LogError("========== AUTHENTICATION FAILED ==========");
            _logger.LogError(authEx, "Authentication error with Service Principal");
            _logger.LogError("TenantId: {TenantId}", tenantId);
            _logger.LogError("ClientId: {ClientId}", clientId);
            _logger.LogError("Error Message: {Message}", authEx.Message);
            _logger.LogError("Possible causes:");
            _logger.LogError("  1. Invalid ClientId or ClientSecret");
            _logger.LogError("  2. Service Principal not granted permissions to SharePoint");
            _logger.LogError("  3. Required API permissions: Sites.ReadWrite.All, Files.ReadWrite.All");
            _logger.LogError("  4. Incorrect TenantId");
            _logger.LogError("===========================================");
            throw;
        }
        catch (Microsoft.Graph.Models.ODataErrors.ODataError graphEx)
        {
            _logger.LogError("========== GRAPH API ERROR ==========");
            _logger.LogError(graphEx, "Microsoft Graph API error");
            _logger.LogError("Error Code: {ErrorCode}", graphEx.Error?.Code ?? "Unknown");
            _logger.LogError("Error Message: {ErrorMessage}", graphEx.Error?.Message ?? "Unknown");
            _logger.LogError("Possible causes:");
            _logger.LogError("  1. Site URL is incorrect or inaccessible");
            _logger.LogError("  2. Service Principal lacks permissions");
            _logger.LogError("  3. Document library name is incorrect");
            _logger.LogError("=====================================");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError("========== UNEXPECTED ERROR ==========");
            _logger.LogError(ex, "Unexpected error during SharePoint initialization");
            _logger.LogError("Error Type: {ErrorType}", ex.GetType().Name);
            _logger.LogError("Error Message: {Message}", ex.Message);
            if (ex.InnerException != null)
            {
                _logger.LogError("Inner Exception: {InnerMessage}", ex.InnerException.Message);
            }
            _logger.LogError("======================================");
            throw;
        }
    }
}
