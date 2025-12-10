namespace BlobReaderFunction.Models;

/// <summary>
/// Result of processing a single file
/// </summary>
public class FileProcessingResult
{
    /// <summary>
    /// Full path of the file
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// Status of the file processing (Success/Failed)
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Error message if processing failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// SharePoint URL of the uploaded file
    /// </summary>
    public string? SharePointUrl { get; set; }

    /// <summary>
    /// Dataverse record ID (GUID) of the created jdi_document activity
    /// </summary>
    public string? DataverseRecordId { get; set; }

    /// <summary>
    /// Status of Dataverse record creation (e.g., "Created", "Failed")
    /// </summary>
    public string? DataverseStatus { get; set; }
}
