# Test script for Premium function app

Write-Host "Testing Premium Function App: JDIBlobSharePointPremium" -ForegroundColor Cyan
Write-Host "URL: https://jdiblobsharepointpremium.azurewebsites.net" -ForegroundColor Yellow

# Get function key
Write-Host "`nGetting function key..." -ForegroundColor Cyan
$masterKey = (az functionapp keys list --name JDIBlobSharePointPremium --resource-group JDI_INTERNAL_DEV_RG --query 'masterKey' -o tsv)
Write-Host "Key obtained: $($masterKey.Substring(0,10))..." -ForegroundColor Green

# Test HealthCheck
Write-Host "`n=== Testing HealthCheck ===" -ForegroundColor Cyan
try {
    $health = Invoke-RestMethod -Uri "https://jdiblobsharepointpremium.azurewebsites.net/api/HealthCheck?code=$masterKey" -Method Get
    Write-Host "HealthCheck SUCCESS!" -ForegroundColor Green
    $health | ConvertTo-Json
} catch {
    Write-Host "HealthCheck FAILED: $($_.Exception.Message)" -ForegroundColor Red
}

# Test ProcessBlobFiles
Write-Host "`n=== Testing ProcessBlobFiles ===" -ForegroundColor Cyan
$body = @{
    blobFolderPath = "CaseDocs/0770001438/Subpoena/"
    maxFiles = 1
} | ConvertTo-Json

try {
    $response = Invoke-RestMethod -Uri "https://jdiblobsharepointpremium.azurewebsites.net/api/ProcessBlobFiles?code=$masterKey" -Method Post -Body $body -ContentType "application/json" -TimeoutSec 180
    Write-Host "`nProcessBlobFiles SUCCESS!" -ForegroundColor Green
    $response | ConvertTo-Json -Depth 10
} catch {
    Write-Host "`nProcessBlobFiles FAILED: $($_.Exception.Message)" -ForegroundColor Red
    if ($_.ErrorDetails.Message) {
        Write-Host "Details: $($_.ErrorDetails.Message)" -ForegroundColor Yellow
    }
}
