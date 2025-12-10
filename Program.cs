using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Graph;
using Azure.Identity;

// ===== MAIN PROGRAM =====
var app = new BlobToSharePointApp();
await app.RunAsync();

// ============================================================================
// APPLICATION CLASS
// ============================================================================

class BlobToSharePointApp
{
    private AppConfig _config = null!;
    private readonly Dictionary<string, string> _folderCache = new Dictionary<string, string>();
    private readonly SemaphoreSlim _folderCacheLock = new SemaphoreSlim(1, 1);

    public async Task RunAsync()
    {
        _config = LoadConfig();

        Console.WriteLine("===========================================");
        Console.WriteLine("  Blob to SharePoint - Testing Console");
        Console.WriteLine("===========================================\n");

        // Get files from blob storage
        Console.Write("Enter folder path (e.g., CaseDocs/0770001438/Subpoena/): ");
        string folderPath = Console.ReadLine() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(folderPath))
        {
            Console.WriteLine("Error: Folder path cannot be empty.");
            return;
        }

        Console.WriteLine($"\n[1/2] Searching for files in '{folderPath}'...\n");
        var files = await GetFilesInFolder(_config.BlobConnectionString, _config.BlobContainerName, folderPath);

        if (files.Count == 0)
        {
            Console.WriteLine($"No files found in '{folderPath}'");
            return;
        }

        Console.WriteLine($"Files found:\n");
        for (int i = 0; i < files.Count; i++)
        {
            Console.WriteLine($"  {i + 1}. {Path.GetFileName(files[i])}");
        }
        Console.WriteLine($"\nTotal: {files.Count} file(s)");

        // Initialize SharePoint and copy files
        Console.WriteLine($"\n[2/2] Copying files to SharePoint...\n");
        await CopyFilesToSharePoint(folderPath, files);
    }

    private async Task<List<string>> GetFilesInFolder(string connectionString, string containerName, string folderPath)
    {
        var files = new List<string>();
        string[] allowedExtensions = { ".pdf", ".doc", ".docx", ".xls", ".xlsx" };

        try
        {
            var containerClient = new BlobServiceClient(connectionString).GetBlobContainerClient(containerName);

            if (!await containerClient.ExistsAsync())
            {
                Console.WriteLine($"Error: Container '{containerName}' does not exist.");
                return files;
            }

            // Ensure folder path ends with /
            if (!folderPath.EndsWith("/"))
                folderPath += "/";

            // Get blobs with prefix filter (including subfolders)
            await foreach (var blob in containerClient.GetBlobsAsync(prefix: folderPath))
            {
                string blobName = blob.Name;

                // Include all files (including those in subfolders)
                string ext = Path.GetExtension(blobName).ToLowerInvariant();
                if (allowedExtensions.Contains(ext))
                {
                    files.Add(blobName);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }

        return files;
    }

    private async Task CopyFilesToSharePoint(string folderPath, List<string> files)
    {
        try
        {
            // Initialize Graph Client
            Console.WriteLine("→ Connecting to SharePoint...");
            var credential = new ClientSecretCredential(
                _config.SharePointTenantId,
                _config.SharePointClientId,
                _config.SharePointClientSecret);

            var graphClient = new GraphServiceClient(credential);

            // Get Site ID and Drive ID
            var siteUri = new Uri(_config.SharePointSiteUrl);
            var sitePath = siteUri.AbsolutePath;
            var hostName = siteUri.Host;

            Console.WriteLine($"  Getting site: {hostName}{sitePath}");
            var site = await graphClient.Sites[hostName + ":" + sitePath].GetAsync();

            if (site?.Id == null)
            {
                Console.WriteLine("✗ Error: Could not find SharePoint site");
                return;
            }

            var drives = await graphClient.Sites[site.Id].Drives.GetAsync();
            var drive = drives?.Value?.FirstOrDefault(d =>
                d.Name != null &&
                d.Name.Equals(_config.SharePointDocumentLibrary, StringComparison.OrdinalIgnoreCase));

            if (drive?.Id == null)
            {
                Console.WriteLine($"✗ Error: Could not find document library '{_config.SharePointDocumentLibrary}'");
                return;
            }

            Console.WriteLine($"✓ Connected to SharePoint");
            Console.WriteLine($"  Site: {site.DisplayName}");
            Console.WriteLine($"  Library: {drive.Name}\n");

            // Initialize Blob Client
            var blobServiceClient = new BlobServiceClient(_config.BlobConnectionString);
            var containerClient = blobServiceClient.GetBlobContainerClient(_config.BlobContainerName);

            // Upload files in parallel
            int successCount = 0;
            int failCount = 0;
            var lockObj = new object();
            var failedFiles = new List<(string FilePath, string ErrorType, string ErrorMessage)>();

            // Configure parallelism (adjust based on network and SharePoint throttling)
            int maxParallelism = 10; // Process 10 files at a time
            Console.WriteLine($"→ Processing {files.Count} files with {maxParallelism} parallel uploads...\n");

            var semaphore = new SemaphoreSlim(maxParallelism);
            var tasks = new List<Task>();

            for (int i = 0; i < files.Count; i++)
            {
                int fileIndex = i; // Capture for closure
                var blobPath = files[i];

                var task = Task.Run(async () =>
                {
                    await semaphore.WaitAsync();
                    try
                    {
                        // Extract the full folder path and file name from blob path
                        var lastSlashIndex = blobPath.LastIndexOf('/');
                        var fileFolderPath = lastSlashIndex > 0 ? blobPath.Substring(0, lastSlashIndex) : string.Empty;
                        var fileName = lastSlashIndex > 0 ? blobPath.Substring(lastSlashIndex + 1) : blobPath;

                        lock (lockObj)
                        {
                            Console.WriteLine($"[{fileIndex + 1}/{files.Count}] Processing: {blobPath}");
                        }

                        // Download from Blob
                        var blobClient = containerClient.GetBlobClient(blobPath);
                        using var memoryStream = new MemoryStream();
                        await blobClient.DownloadToAsync(memoryStream);
                        memoryStream.Position = 0;

                        var sizeKB = memoryStream.Length / 1024.0;
                        lock (lockObj)
                        {
                            Console.WriteLine($"  → Downloaded from Blob ({sizeKB:F2} KB)");
                        }

                        // Ensure folder exists in SharePoint (use full blob path structure)
                        string targetFolderId = "root";
                        if (!string.IsNullOrWhiteSpace(fileFolderPath))
                        {
                            lock (lockObj)
                            {
                                Console.WriteLine($"  → Creating/verifying folder: {fileFolderPath}");
                            }
                            targetFolderId = await EnsureSharePointFolder(graphClient, drive.Id, fileFolderPath);
                        }

                        // Check if file already exists and delete it to avoid conflicts
                        try
                        {
                            var existingItem = await graphClient.Drives[drive.Id]
                                .Items[targetFolderId]
                                .ItemWithPath(fileName)
                                .GetAsync();
                            
                            if (existingItem?.Id != null)
                            {
                                lock (lockObj)
                                {
                                    Console.WriteLine($"  → File exists, deleting old version...");
                                }
                                await graphClient.Drives[drive.Id]
                                    .Items[existingItem.Id]
                                    .DeleteAsync();
                                
                                // Small delay to ensure deletion is processed
                                await Task.Delay(100);
                            }
                        }
                        catch (Microsoft.Graph.Models.ODataErrors.ODataError)
                        {
                            // File doesn't exist, which is fine - we can proceed with upload
                        }

                        // Upload to SharePoint
                        await graphClient.Drives[drive.Id]
                            .Items[targetFolderId]
                            .ItemWithPath(fileName)
                            .Content
                            .PutAsync(memoryStream);

                        lock (lockObj)
                        {
                            successCount++;
                            Console.WriteLine($"  ✓ Uploaded to SharePoint: {fileFolderPath}/{fileName} [{successCount}/{files.Count}]\n");
                        }
                    }
                    catch (Microsoft.Graph.Models.ODataErrors.ODataError graphEx)
                    {
                        lock (lockObj)
                        {
                            failCount++;
                            var errorCode = graphEx.Error?.Code ?? "Unknown";
                            var errorMsg = graphEx.Error?.Message ?? "Unknown error";
                            failedFiles.Add((blobPath, $"Graph API Error [{errorCode}]", errorMsg));
                            Console.WriteLine($"  ✗ Graph API Error [{errorCode}]: {errorMsg}");
                            Console.WriteLine($"     File: {blobPath}\n");
                        }
                    }
                    catch (Azure.RequestFailedException azEx)
                    {
                        lock (lockObj)
                        {
                            failCount++;
                            failedFiles.Add((blobPath, $"Azure Storage Error [{azEx.Status}]", azEx.Message));
                            Console.WriteLine($"  ✗ Azure Storage Error [{azEx.Status}]: {azEx.Message}");
                            Console.WriteLine($"     File: {blobPath}\n");
                        }
                    }
                    catch (Exception ex)
                    {
                        lock (lockObj)
                        {
                            failCount++;
                            failedFiles.Add((blobPath, ex.GetType().Name, ex.Message));
                            Console.WriteLine($"  ✗ Error ({ex.GetType().Name}): {ex.Message}");
                            Console.WriteLine($"     File: {blobPath}\n");
                        }
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                });

                tasks.Add(task);
            }

            // Wait for all uploads to complete
            await Task.WhenAll(tasks);

            Console.WriteLine("===========================================");
            Console.WriteLine("  Upload Summary");
            Console.WriteLine("===========================================");
            Console.WriteLine($"Total files: {files.Count}");
            Console.WriteLine($"Success: {successCount}");
            Console.WriteLine($"Failed: {failCount}");
            
            if (failedFiles.Count > 0)
            {
                Console.WriteLine("\n===========================================");
                Console.WriteLine("  Failed Files Details");
                Console.WriteLine("===========================================");
                
                // Group failures by error type
                var groupedErrors = failedFiles.GroupBy(f => f.ErrorType);
                foreach (var errorGroup in groupedErrors)
                {
                    Console.WriteLine($"\n{errorGroup.Key} ({errorGroup.Count()} files):");
                    foreach (var (filePath, _, errorMessage) in errorGroup.Take(5))
                    {
                        Console.WriteLine($"  • {filePath}");
                        Console.WriteLine($"    → {errorMessage}");
                    }
                    if (errorGroup.Count() > 5)
                    {
                        Console.WriteLine($"  ... and {errorGroup.Count() - 5} more files with similar error");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ Error: {ex.Message}");
        }
    }

    private async Task<string> EnsureSharePointFolder(GraphServiceClient graphClient, string driveId, string folderPath)
    {
        // Use lock for entire folder creation process to prevent race conditions
        await _folderCacheLock.WaitAsync();
        try
        {
            // Check cache first
            if (_folderCache.TryGetValue(folderPath, out string? cachedFolderId))
            {
                return cachedFolderId;
            }

            var folderParts = folderPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            string parentFolderId = "root";
            string currentPath = "";

            foreach (var folderName in folderParts)
            {
                currentPath = string.IsNullOrEmpty(currentPath) ? folderName : $"{currentPath}/{folderName}";

                // Check if this partial path is cached
                if (_folderCache.TryGetValue(currentPath, out string? cachedId))
                {
                    parentFolderId = cachedId;
                    continue;
                }

                try
                {
                    var children = await graphClient.Drives[driveId]
                        .Items[parentFolderId]
                        .Children
                        .GetAsync();

                    var existingFolder = children?.Value?.FirstOrDefault(item =>
                        item.Folder != null &&
                        item.Name != null &&
                        item.Name.Equals(folderName, StringComparison.OrdinalIgnoreCase));

                    if (existingFolder?.Id != null)
                    {
                        parentFolderId = existingFolder.Id;
                    }
                    else
                    {
                        var newFolder = new Microsoft.Graph.Models.DriveItem
                        {
                            Name = folderName,
                            Folder = new Microsoft.Graph.Models.Folder()
                        };

                        var createdFolder = await graphClient.Drives[driveId]
                            .Items[parentFolderId]
                            .Children
                            .PostAsync(newFolder);

                        parentFolderId = createdFolder!.Id!;
                    }
                }
                catch (Microsoft.Graph.Models.ODataErrors.ODataError ex) when (ex.Error?.Code == "nameAlreadyExists")
                {
                    // Folder was created by another thread, fetch it
                    var children = await graphClient.Drives[driveId]
                        .Items[parentFolderId]
                        .Children
                        .GetAsync();

                    var existingFolder = children?.Value?.FirstOrDefault(item =>
                        item.Folder != null &&
                        item.Name != null &&
                        item.Name.Equals(folderName, StringComparison.OrdinalIgnoreCase));

                    if (existingFolder?.Id != null)
                    {
                        parentFolderId = existingFolder.Id;
                    }
                    else
                    {
                        throw; // If we still can't find it, re-throw
                    }
                }

                // Cache this folder path
                _folderCache[currentPath] = parentFolderId;
            }

            return parentFolderId;
        }
        finally
        {
            _folderCacheLock.Release();
        }
    }

    private static AppConfig LoadConfig()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        return new AppConfig
        {
            BlobConnectionString = config["AzureBlobStorage:ConnectionString"] ?? throw new Exception("Blob ConnectionString not found"),
            BlobContainerName = config["AzureBlobStorage:ContainerName"] ?? throw new Exception("Blob ContainerName not found"),
            SharePointSiteUrl = config["SharePoint:SiteUrl"] ?? throw new Exception("SharePoint SiteUrl not found"),
            SharePointDocumentLibrary = config["SharePoint:DocumentLibrary"] ?? throw new Exception("SharePoint DocumentLibrary not found"),
            SharePointClientId = config["SharePoint:ClientId"] ?? throw new Exception("SharePoint ClientId not found"),
            SharePointClientSecret = config["SharePoint:ClientSecret"] ?? throw new Exception("SharePoint ClientSecret not found"),
            SharePointTenantId = config["SharePoint:TenantId"] ?? throw new Exception("SharePoint TenantId not found")
        };
    }
}

// ============================================================================
// DATA CLASSES
// ============================================================================

class AppConfig
{
    public string BlobConnectionString { get; set; } = string.Empty;
    public string BlobContainerName { get; set; } = string.Empty;
    public string SharePointSiteUrl { get; set; } = string.Empty;
    public string SharePointDocumentLibrary { get; set; } = string.Empty;
    public string SharePointClientId { get; set; } = string.Empty;
    public string SharePointClientSecret { get; set; } = string.Empty;
    public string SharePointTenantId { get; set; } = string.Empty;
}
