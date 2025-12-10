# Azure Blob to SharePoint File Migration

A production-ready Azure Function and Console application for copying files from Azure Blob Storage to SharePoint Online with automatic folder structure creation.

## 🎯 Features

### Azure Function (Primary)
- ✅ **Single file processing** - Designed for Azure Data Factory integration
- ✅ **Automatic folder creation** - Creates SharePoint folder structure from file path
- ✅ **SharePoint URL output** - Returns direct link to uploaded files
- ✅ **Cross-cloud support** - Azure Gov Blob Storage → Azure Public SharePoint
- ✅ **Premium Plan** - No cold starts, always-on, stable performance
- ✅ **Comprehensive logging** - Detailed operation tracking

### Console Application (Alternative)
- **Batch processing** - Process multiple folders with configurable batches
- **File type filtering** - PDF, DOC, DOCX, XLS, XLSX support
- **Folder depth grouping** - Organize by folder depth levels
- **10 concurrent uploads** - Parallel processing with thread-safe operations

## 📋 Prerequisites

- .NET 8.0 SDK or later
- Azure Subscription
- Azure Blob Storage account (Government or Public Cloud)
- SharePoint Online site
- Azure AD App Registration with permissions:
  - `Sites.ReadWrite.All` (Application)
  - `Files.ReadWrite.All` (Application)
  - ⚠️ **Admin consent must be granted**

## 🔐 Security Setup

### ⚠️ **CRITICAL: Sensitive Files**
The following files contain secrets and are excluded from git:
- `local.settings.json` - Azure Function secrets
- `appsettings.json` - Console app secrets

**Never commit these files!** Use the `.example` versions as templates.

### For Azure Function

1. **Copy configuration template**
   ```bash
   cd BlobReaderFunction
   cp local.settings.example.json local.settings.json
   ```

2. **Edit `local.settings.json`** with your credentials:
   ```json
   {
     "IsEncrypted": false,
     "Values": {
       "AzureWebJobsStorage": "UseDevelopmentStorage=true",
       "FUNCTIONS_WORKER_RUNTIME": "dotnet-isolated",
       "BLOB_CONNECTION_STRING": "DefaultEndpointsProtocol=https;AccountName=YOUR_ACCOUNT;AccountKey=YOUR_KEY;EndpointSuffix=core.usgovcloudapi.net",
       "BLOB_CONTAINER_NAME": "your-container-name",
       "SP_SITE_URL": "https://yourcompany.sharepoint.com/sites/YourSite",
       "SP_DOCUMENT_LIBRARY": "YourLibrary",
       "SP_CLIENT_ID": "your-client-id",
       "SP_CLIENT_SECRET": "your-client-secret",
       "SP_TENANT_ID": "your-tenant-id"
     }
   }
   ```

### For Console Application

1. **Copy configuration template**
   ```bash
   cp appsettings.example.json appsettings.json
   ```

2. **Edit `appsettings.json`** with your credentials

## 🚀 Quick Start

### Azure Function (Recommended for Production)

**Deployed Function URL:** `https://jdiblobsharepointpremium.azurewebsites.net`

#### Test locally:
```bash
cd BlobReaderFunction
func start
```

#### Test the function:
```bash
# Using PowerShell
$body = @{
    blobFilePath = "CaseDocs/folder/document.pdf"
} | ConvertTo-Json

Invoke-RestMethod -Method Post -Uri "http://localhost:7071/api/ProcessBlobFiles" -Body $body -ContentType "application/json"
```

#### Expected Response:
```json
{
  "status": "Success",
  "totalFiles": 1,
  "successfulFiles": [
    {
      "fileName": "document.pdf",
      "folderPath": "CaseDocs/folder",
      "sharePointUrl": "https://yourcompany.sharepoint.com/sites/YourSite/_layouts/15/Doc.aspx?sourcedoc=..."
    }
  ],
  "failedFiles": []
}
```

### Console Application

```bash
dotnet run
# Enter folder path when prompted
```

## 📖 Usage

### Azure Function API

**Endpoint:** `POST /api/ProcessBlobFiles`

**Input:**
```json
{
  "blobFilePath": "CaseDocs/0770001438/Subpoena/document.pdf"
}
```

**Output:**
```json
{
  "status": "Success",
  "totalFiles": 1,
  "successfulFiles": [
    {
      "fileName": "document.pdf",
      "folderPath": "CaseDocs/0770001438/Subpoena",
      "sharePointUrl": "https://yoursite.sharepoint.com/..."
    }
  ],
  "failedFiles": []
}
```

### Azure Data Factory Integration

```json
{
  "name": "CopyBlobToSharePoint",
  "type": "AzureFunctionActivity",
  "typeProperties": {
    "functionName": "ProcessBlobFiles",
    "method": "POST",
    "body": {
      "blobFilePath": "@{item().filePath}"
    }
  }
}
```

## 🏗️ Architecture

```
Azure Blob Storage (Gov Cloud) 
    ↓
Azure Function (Premium EP1)
    ↓ Microsoft Graph SDK
SharePoint Online (Public Cloud)
```

**Key Design Decisions:**
- ✅ Single file per request for ADF integration
- ✅ Automatic folder structure creation in SharePoint
- ✅ Returns SharePoint URL for tracking
- ✅ Thread-safe folder operations
- ✅ Supports file overwrite

## 🛠️ Configuration Reference

### Environment Variables

| Variable | Required | Example | Description |
|----------|----------|---------|-------------|
| `BLOB_CONNECTION_STRING` | Yes | `DefaultEndpointsProtocol=https;AccountName=...` | Azure Blob Storage connection string |
| `BLOB_CONTAINER_NAME` | Yes | `pbkextract-copy` | Blob container name |
| `SP_SITE_URL` | Yes | `https://company.sharepoint.com/sites/Site` | SharePoint site URL |
| `SP_DOCUMENT_LIBRARY` | Yes | `Documents` | SharePoint library name |
| `SP_CLIENT_ID` | Yes | `206f87c8-...` | Azure AD app client ID |
| `SP_CLIENT_SECRET` | Yes | `xxx~...` | Azure AD app client secret |
| `SP_TENANT_ID` | Yes | `guid-...` | Azure AD tenant ID |

### Azure AD App Permissions

Required API permissions for the app registration:
- `Microsoft Graph` → `Sites.ReadWrite.All` (Application)
- `Microsoft Graph` → `Files.ReadWrite.All` (Application)

**⚠️ Admin consent required!**

## 🧪 Testing

Comprehensive test scripts included:
- `test-azure-function.ps1` - Test deployed function
- `test-migration.ps1` - Test local function
- `test-function.ps1` - Test console app

## 📦 Deployment

### Deploy to Azure Functions

```bash
cd BlobReaderFunction
func azure functionapp publish JDIBlobSharePointPremium
```

**Current Deployment:**
- Resource Group: `JDIBlobSharePointPremium`
- Location: `West US 2`
- Plan: Premium EP1 (no cold starts)
- URL: `https://jdiblobsharepointpremium.azurewebsites.net`

## 🐛 Troubleshooting

### Common Issues

1. **401 Unauthorized to SharePoint**
   - Verify SP_CLIENT_ID matches the app registration
   - Ensure admin consent granted for API permissions
   - Check SP_CLIENT_SECRET is valid and not expired

2. **Blob not found**
   - Verify BLOB_CONNECTION_STRING points to correct storage
   - Check BLOB_CONTAINER_NAME matches your container
   - Ensure blobFilePath includes correct path

3. **SharePoint folder creation fails**
   - Verify SP_DOCUMENT_LIBRARY exists
   - Check app has Sites.ReadWrite.All permission
   - Ensure no invalid characters in folder names

## 🔒 Security Best Practices

✅ **Implemented:**
- Secrets excluded from git (`.gitignore`)
- Example configuration files provided
- Environment variable injection
- Premium plan with VNet integration support

⚠️ **Never commit:**
- `local.settings.json`
- `appsettings.json`
- Any files with real connection strings or keys

✅ **Safe to commit:**
- `local.settings.example.json`
- `appsettings.example.json`
- All source code files

## 📝 License

MIT License

## 🤝 Contributing

1. Fork the repository
2. Create your feature branch
3. Never commit secrets
4. Submit a pull request
