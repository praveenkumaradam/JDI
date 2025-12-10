# Azure Blob to SharePoint File Migration with Dataverse Tracking

A production-ready Azure Function and Console application for copying files from Azure Blob Storage to SharePoint Online, with automatic record creation in Dataverse for tracking and auditing.

## 🎯 Features

### Azure Function (Primary)
- ✅ **Single file processing** - Designed for Azure Data Factory integration
- ✅ **Automatic folder creation** - Creates SharePoint folder structure from file path
- ✅ **SharePoint URL output** - Returns direct link to uploaded files
- ✅ **Dataverse record tracking** - Automatically creates a tracking record for each file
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
- Microsoft Dataverse environment (for tracking records)
- Azure AD App Registration with permissions:
  - **For SharePoint:** `Sites.ReadWrite.All`, `Files.ReadWrite.All` (Application)
  - **For Dataverse:** Appropriate permissions to create records
  - ⚠️ **Admin consent must be granted for all permissions**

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
       "SP_TENANT_ID": "your-tenant-id",
       "DATAVERSE_TENANT_ID": "your-tenant-id",
       "DATAVERSE_CLIENT_ID": "your-dataverse-client-id",
       "DATAVERSE_CLIENT_SECRET": "your-dataverse-client-secret",
       "DATAVERSE_RESOURCE_URL": "https://yourorg.crm9.dynamics.com"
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

**Output (Enhanced with Dataverse):**
```json
{
  "status": "Success",
  "message": "Successfully copied file to SharePoint and created Dataverse record",
  "folderPath": "CaseDocs/0770001438/Subpoena/document.pdf",
  "filesCount": 1,
  "filesProcessed": 1,
  "filesFailed": 0,
  "successfulFiles": [
    {
      "fileName": "CaseDocs/0770001438/Subpoena/document.pdf",
      "status": "Success",
      "sharePointUrl": "https://yoursite.sharepoint.com/.../document.pdf",
      "dataverseRecordId": "12345678-abcd-1234-5678-123456789abc",
      "dataverseStatus": "Created"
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

## 📊 Dataverse Integration (NEW!)

### What is Dataverse?
Dataverse is Microsoft's cloud database where we store information about each file that gets copied. Think of it as a **digital filing cabinet** that keeps a detailed record of every document that moves through the system.

### Why Do We Track Files in Dataverse?
1. **Complete History** - Know exactly which files were moved, when, and where they are now
2. **Easy Searching** - Find any file quickly by searching the database
3. **Audit Trail** - Meet compliance requirements by maintaining detailed records
4. **Reporting** - Generate reports on file migration progress and status
5. **Integration** - Other Microsoft applications (Power Apps, Power Automate) can use this data

### How It Works (Simple Explanation)

**Step-by-Step Process:**

1. **File Upload Starts**
   - A file is identified in Azure Blob Storage (your temporary storage location)
   - Example: `CaseDocs/0770001438/Subpoena/Court Document.pdf`

2. **File Copies to SharePoint**
   - The file is copied to SharePoint (your permanent document library)
   - A unique web link is created so you can view the file online
   - Example link: `https://yoursite.sharepoint.com/.../Court%20Document.pdf`

3. **Record Created in Dataverse** ⭐ NEW!
   - The system automatically creates a tracking record in Dataverse
   - This record contains three important pieces of information:
     - **Subject**: The file name (`Court Document.pdf`)
     - **Filename**: The full original path (`CaseDocs/0770001438/Subpoena/Court Document.pdf`)
     - **URL**: The SharePoint link where the file lives now
   
4. **Confirmation Returned**
   - You get a response confirming everything worked
   - The response includes the Dataverse record ID for future reference

### What Gets Stored in Dataverse?

Each file creates one record in a Dataverse table called **"jdi_document"** with these fields:

| Field Name | What It Stores | Example |
|------------|----------------|---------|
| **Subject** | The file name only | `Court Document.pdf` |
| **jdi_filename** | The complete original file path | `CaseDocs/0770001438/Subpoena/Court Document.pdf` |
| **jdi_url** | Direct link to the file in SharePoint | `https://yoursite.sharepoint.com/.../Court%20Document.pdf` |
| **Activity ID** | Unique tracking number (automatically generated) | `12345678-abcd-...` |

### Enhanced Response with Dataverse Info

**Before (without Dataverse):**
```json
{
  "status": "Success",
  "message": "Successfully copied file to SharePoint",
  "successfulFiles": [
    {
      "fileName": "Court Document.pdf",
      "sharePointUrl": "https://yoursite.sharepoint.com/.../Court%20Document.pdf"
    }
  ]
}
```

**Now (with Dataverse tracking):**
```json
{
  "status": "Success",
  "message": "Successfully copied file to SharePoint and created Dataverse record",
  "successfulFiles": [
    {
      "fileName": "Court Document.pdf",
      "sharePointUrl": "https://yoursite.sharepoint.com/.../Court%20Document.pdf",
      "dataverseRecordId": "12345678-abcd-1234-5678-123456789abc",
      "dataverseStatus": "Created"
    }
  ]
}
```

### Error Handling & Data Consistency

**Important:** The system follows an "all or nothing" approach:

- ✅ If **both** SharePoint upload AND Dataverse record creation succeed → **Success**
- ❌ If SharePoint succeeds but Dataverse fails → **Error reported** (file remains in SharePoint but you're notified)
- ❌ If SharePoint fails → **Error reported** (nothing happens in Dataverse)

This ensures you always know the complete status and can investigate any issues.

### Configuration for Dataverse

Add these settings to your Azure Function configuration:

```json
{
  "DATAVERSE_TENANT_ID": "your-azure-tenant-id",
  "DATAVERSE_CLIENT_ID": "your-app-registration-client-id",
  "DATAVERSE_CLIENT_SECRET": "your-app-registration-secret",
  "DATAVERSE_RESOURCE_URL": "https://yourorg.crm9.dynamics.com"
}
```

**Finding Your Dataverse URL:**
1. Go to [Power Platform Admin Center](https://admin.powerplatform.microsoft.com/)
2. Select your environment
3. Look for the **Environment URL** - this is your `DATAVERSE_RESOURCE_URL`
4. For Government Cloud (GCC), it typically ends with `.crm9.dynamics.com`

### Benefits Summary

| Benefit | Description |
|---------|-------------|
| 🔍 **Searchability** | Find any migrated file instantly by searching Dataverse |
| 📈 **Progress Tracking** | See how many files have been migrated at any time |
| 🔒 **Audit Compliance** | Maintain complete records for regulatory requirements |
| 🔗 **Quick Access** | Click the stored URL to open any file directly in SharePoint |
| 🤝 **Integration Ready** | Build Power Apps or Power Automate flows using this data |
| ⚠️ **Error Detection** | Immediately know if any file failed to track properly |

## 🏗️ Architecture

```
Azure Blob Storage (Gov Cloud) 
    ↓
Azure Function (Premium EP1)
    ↓ Microsoft Graph SDK
SharePoint Online (Public Cloud)
    ↓
Dataverse (Creates tracking record)
```

**Key Design Decisions:**
- ✅ Single file per request for ADF integration
- ✅ Automatic folder structure creation in SharePoint
- ✅ Automatic tracking record creation in Dataverse
- ✅ Returns SharePoint URL and Dataverse record ID
- ✅ Thread-safe folder operations
- ✅ Supports file overwrite
- ✅ Fails entire operation if either SharePoint or Dataverse fails (ensures data consistency)

## 🛠️ Configuration Reference

### Environment Variables

| Variable | Required | Example | Description |
|----------|----------|---------|-------------|
| `BLOB_CONNECTION_STRING` | Yes | `DefaultEndpointsProtocol=https;AccountName=...` | Azure Blob Storage connection string |
| `BLOB_CONTAINER_NAME` | Yes | `pbkextract-copy` | Blob container name |
| `SP_SITE_URL` | Yes | `https://company.sharepoint.com/sites/Site` | SharePoint site URL |
| `SP_DOCUMENT_LIBRARY` | Yes | `Documents` | SharePoint library name |
| `SP_CLIENT_ID` | Yes | `206f87c8-...` | Azure AD app client ID for SharePoint |
| `SP_CLIENT_SECRET` | Yes | `xxx~...` | Azure AD app client secret for SharePoint |
| `SP_TENANT_ID` | Yes | `guid-...` | Azure AD tenant ID |
| `DATAVERSE_TENANT_ID` | Yes | `guid-...` | Azure AD tenant ID (same as above) |
| `DATAVERSE_CLIENT_ID` | Yes | `206f87c8-...` | Azure AD app client ID for Dataverse |
| `DATAVERSE_CLIENT_SECRET` | Yes | `xxx~...` | Azure AD app client secret for Dataverse |
| `DATAVERSE_RESOURCE_URL` | Yes | `https://yourorg.crm9.dynamics.com` | Your Dataverse environment URL |

### Azure AD App Permissions

Required API permissions for the app registration:

**For SharePoint Access:**
- `Microsoft Graph` → `Sites.ReadWrite.All` (Application)
- `Microsoft Graph` → `Files.ReadWrite.All` (Application)

**For Dataverse Access:**
- `Dynamics CRM` → `user_impersonation` (Delegated) OR
- Configure Service Principal access in Dataverse environment

**⚠️ Admin consent required for all permissions!**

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

4. **Dataverse authentication fails** ⭐ NEW
   - Verify DATAVERSE_RESOURCE_URL is correct (check in Power Platform Admin Center)
   - Ensure DATAVERSE_CLIENT_ID and DATAVERSE_CLIENT_SECRET are valid
   - Confirm the app registration has permissions to access Dataverse
   - Check that admin consent has been granted for Dataverse permissions

5. **Dataverse record creation fails** ⭐ NEW
   - Verify the `jdi_document` table exists in your Dataverse environment
   - Check that field names are correct: `subject`, `jdi_filename`, `jdi_url`
   - Ensure the app has write permissions to the Dataverse environment
   - Review Azure Function logs for detailed error messages

6. **File in SharePoint but no Dataverse record** ⭐ NEW
   - This indicates Dataverse creation failed after successful SharePoint upload
   - Check the error response for specific Dataverse failure details
   - File is safe in SharePoint - you can manually create the Dataverse record if needed
   - Review logs to identify the root cause and prevent future occurrences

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
