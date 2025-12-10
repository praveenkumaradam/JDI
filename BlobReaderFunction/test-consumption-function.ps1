# Test script for JDIBlobSharePointFunc Azure Function
# This script tests the ProcessBlobFiles function deployed on Consumption plan

Write-Host "Testing Azure Function: JDIBlobSharePointFunc" -ForegroundColor Cyan
Write-Host "==========================================" -ForegroundColor Cyan
Write-Host ""

# Get the master key
Write-Host "Retrieving function key..." -ForegroundColor Yellow
$masterKey = (az functionapp keys list --name JDIBlobSharePointFunc --resource-group JDI_INTERNAL_DEV_RG --query "masterKey" --output tsv).Trim()

if ([string]::IsNullOrEmpty($masterKey)) {
    Write-Host "ERROR: Could not retrieve function key" -ForegroundColor Red
    exit 1
}

Write-Host "Key retrieved successfully" -ForegroundColor Green
Write-Host ""

# Prepare the request
$functionUrl = "https://jdiblobsharepointfunc.azurewebsites.net/api/ProcessBlobFiles?code=$masterKey"
$body = @{
    blobFolderPath = "CaseDocs/0770001438/Subpoena/"
} | ConvertTo-Json

Write-Host "Function URL: https://jdiblobsharepointfunc.azurewebsites.net/api/ProcessBlobFiles" -ForegroundColor Cyan
Write-Host "Request Body:" -ForegroundColor Cyan
Write-Host $body -ForegroundColor White
Write-Host ""

# Make the request
Write-Host "Sending request to Azure Function..." -ForegroundColor Yellow
try {
    $response = Invoke-RestMethod -Uri $functionUrl -Method Post -Body $body -ContentType "application/json"
    
    Write-Host ""
    Write-Host "SUCCESS! Function executed successfully" -ForegroundColor Green
    Write-Host "==========================================" -ForegroundColor Green
    Write-Host ""
    Write-Host "Response:" -ForegroundColor Cyan
    $response | ConvertTo-Json -Depth 10 | Write-Host -ForegroundColor White
    
} catch {
    Write-Host ""
    Write-Host "ERROR: Function call failed" -ForegroundColor Red
    Write-Host "==========================================" -ForegroundColor Red
    Write-Host ""
    Write-Host "Error Details:" -ForegroundColor Yellow
    Write-Host $_.Exception.Message -ForegroundColor Red
    
    if ($_.Exception.Response) {
        Write-Host ""
        Write-Host "HTTP Status Code: $($_.Exception.Response.StatusCode.value__)" -ForegroundColor Red
        Write-Host "Status Description: $($_.Exception.Response.StatusDescription)" -ForegroundColor Red
    }
    
    exit 1
}
