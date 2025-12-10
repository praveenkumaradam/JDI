# Azure Function Deployment Script
# This script configures app settings and deploys the function to Azure

$functionAppName = "BlobtoSharePointFunction"
$resourceGroup = "blobtosharepointfunction"
$zipPath = "c:\Users\adamp\Downloads\JDI Project\Blob2SharePointFunction\BlobtoSQLServerFileMovement\BlobReaderFunction\BlobReaderFunction.zip"

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Azure Function Deployment" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "Function App: $functionAppName" -ForegroundColor White
Write-Host "Resource Group: $resourceGroup" -ForegroundColor White
Write-Host ""

# Check if ZIP exists
if (-not (Test-Path $zipPath)) {
    Write-Host "❌ Error: Deployment package not found at $zipPath" -ForegroundColor Red
    exit 1
}

Write-Host "✅ Deployment package found: $(((Get-Item $zipPath).Length / 1MB).ToString('0.00')) MB" -ForegroundColor Green
Write-Host ""

# Step 1: Configure App Settings
Write-Host "Step 1: Configuring Application Settings..." -ForegroundColor Yellow
Write-Host ""

$settings = @{
    "AzureBlobStorage__ConnectionString" = "YOUR_BLOB_CONNECTION_STRING"
    "AzureBlobStorage__ContainerName" = "YOUR_CONTAINER_NAME"
    "SharePoint__SiteUrl" = "https://YOUR_COMPANY.sharepoint.com/sites/YOUR_SITE"
    "SharePoint__DocumentLibrary" = "Documents"
    "SharePoint__ClientId" = "YOUR_CLIENT_ID"
    "SharePoint__ClientSecret" = "YOUR_CLIENT_SECRET"
    "SharePoint__TenantId" = "YOUR_TENANT_ID"
}

try {
    # Use REST API to update app settings
    $accessToken = (az account get-access-token --query accessToken -o tsv)
    $subscriptionId = "e28a8d7b-decf-4b5b-ba88-a4b6c43308ea"
    
    $uri = "https://management.azure.com/subscriptions/$subscriptionId/resourceGroups/$resourceGroup/providers/Microsoft.Web/sites/$functionAppName/config/appsettings?api-version=2022-03-01"
    
    # Get existing settings
    Write-Host "  Retrieving existing settings..." -ForegroundColor Gray
    $existingSettings = Invoke-RestMethod -Uri $uri -Method Get -Headers @{Authorization = "Bearer $accessToken"} -ContentType "application/json"
    
    # Merge settings
    foreach ($key in $settings.Keys) {
        $existingSettings.properties[$key] = $settings[$key]
    }
    
    # Update settings
    Write-Host "  Updating app settings..." -ForegroundColor Gray
    $body = $existingSettings | ConvertTo-Json -Depth 10
    Invoke-RestMethod -Uri $uri -Method Put -Headers @{Authorization = "Bearer $accessToken"} -Body $body -ContentType "application/json" | Out-Null
    
    Write-Host "✅ App settings configured successfully" -ForegroundColor Green
}
catch {
    Write-Host "⚠️  Warning: Could not update app settings via API" -ForegroundColor Yellow
    Write-Host "   You may need to set them manually in Azure Portal" -ForegroundColor Yellow
}

Write-Host ""

# Step 2: Deploy Function
Write-Host "Step 2: Deploying Function Code..." -ForegroundColor Yellow
Write-Host ""

try {
    $publishUrl = "https://$functionAppName.scm.azurewebsites.net/api/zipdeploy"
    
    Write-Host "  Uploading deployment package..." -ForegroundColor Gray
    Write-Host "  This may take a few minutes..." -ForegroundColor Gray
    
    $creds = az functionapp deployment list-publishing-credentials --name $functionAppName --resource-group $resourceGroup --query "{username:publishingUserName, password:publishingPassword}" -o json | ConvertFrom-Json
    
    $pair = "$($creds.username):$($creds.password)"
    $bytes = [System.Text.Encoding]::ASCII.GetBytes($pair)
    $base64 = [System.Convert]::ToBase64String($bytes)
    
    $headers = @{
        Authorization = "Basic $base64"
    }
    
    $response = Invoke-RestMethod -Uri $publishUrl -Method Post -InFile $zipPath -Headers $headers -ContentType "application/zip"
    
    Write-Host ""
    Write-Host "✅ Function deployed successfully!" -ForegroundColor Green
    Write-Host ""
    Write-Host "========================================" -ForegroundColor Green
    Write-Host "Deployment Complete!" -ForegroundColor Green
    Write-Host "========================================" -ForegroundColor Green
    Write-Host ""
    Write-Host "Function URL: https://$functionAppName.azurewebsites.net/api/ProcessBlobFiles" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "Test your function with:" -ForegroundColor Yellow
    Write-Host '  $body = @{ blobFolderPath = "CaseDocs/0770001438/Subpoena/" } | ConvertTo-Json' -ForegroundColor White
    Write-Host "  `$uri = `"https://$functionAppName.azurewebsites.net/api/ProcessBlobFiles`"" -ForegroundColor White
    Write-Host '  Invoke-RestMethod -Uri $uri -Method Post -Body $body -ContentType "application/json"' -ForegroundColor White
    Write-Host ""
}
catch {
    Write-Host ""
    Write-Host "❌ Deployment failed: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host ""
    Write-Host "Alternative: Deploy via Azure Portal" -ForegroundColor Yellow
    Write-Host "1. Go to https://portal.azure.com" -ForegroundColor White
    Write-Host "2. Navigate to Function App: $functionAppName" -ForegroundColor White
    Write-Host "3. Click 'Deployment Center' > 'Manual Deployment (Push/FTP)'" -ForegroundColor White
    Write-Host "4. Upload: $zipPath" -ForegroundColor White
    Write-Host ""
}
