# Test Script - Blob to SharePoint Migration
# This script tests the Azure Function with a specific folder path

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Blob to SharePoint Migration - Test" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Test Configuration
$functionUrl = "http://localhost:7071/api/ProcessBlobFiles"
$testFolderPath = Read-Host "Enter the Blob folder path to test (e.g., CaseDocs/0770001438/Subpoena/)"

if ([string]::IsNullOrWhiteSpace($testFolderPath)) {
    Write-Host "❌ Error: Folder path cannot be empty" -ForegroundColor Red
    exit
}

Write-Host ""
Write-Host "Configuration:" -ForegroundColor Yellow
Write-Host "  Function URL: $functionUrl" -ForegroundColor White
Write-Host "  Folder Path:  $testFolderPath" -ForegroundColor White
Write-Host "  SharePoint:   https://justicedigitalinnovations.sharepoint.com/sites/JDISJCDADataMigration" -ForegroundColor White
Write-Host "  Library:      Documents" -ForegroundColor White
Write-Host ""

$body = @{
    blobFolderPath = $testFolderPath
} | ConvertTo-Json

Write-Host "⏳ Sending request to Azure Function..." -ForegroundColor Yellow
Write-Host ""

$stopwatch = [System.Diagnostics.Stopwatch]::StartNew()

try {
    $response = Invoke-RestMethod -Uri $functionUrl -Method Post -Body $body -ContentType "application/json" -TimeoutSec 300
    
    $stopwatch.Stop()
    
    Write-Host "========================================" -ForegroundColor Green
    Write-Host "✅ Response Received" -ForegroundColor Green
    Write-Host "========================================" -ForegroundColor Green
    Write-Host ""
    Write-Host "Status:          " -NoNewline; Write-Host $response.status -ForegroundColor $(if($response.status -eq "Success"){"Green"}else{"Yellow"})
    Write-Host "Message:         " -NoNewline; Write-Host $response.message -ForegroundColor White
    Write-Host "Folder Path:     " -NoNewline; Write-Host $response.folderPath -ForegroundColor White
    Write-Host ""
    Write-Host "--- File Statistics ---" -ForegroundColor Cyan
    Write-Host "Files Found:     " -NoNewline; Write-Host $response.filesCount -ForegroundColor White
    Write-Host "Files Processed: " -NoNewline; Write-Host $response.filesProcessed -ForegroundColor Green
    Write-Host "Files Failed:    " -NoNewline; Write-Host $response.filesFailed -ForegroundColor $(if($response.filesFailed -eq 0){"Green"}else{"Red"})
    Write-Host ""
    
    if ($response.filesFailed -gt 0 -and $response.failedFiles) {
        Write-Host "--- Failed Files ---" -ForegroundColor Red
        foreach ($failed in $response.failedFiles) {
            Write-Host "  ❌ $($failed.fileName)" -ForegroundColor Red
            Write-Host "     Error: $($failed.errorMessage)" -ForegroundColor Yellow
        }
        Write-Host ""
    }
    
    Write-Host "Execution Time:  " -NoNewline; Write-Host "$($stopwatch.Elapsed.TotalSeconds.ToString('0.00')) seconds" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "✅ Check SharePoint at:" -ForegroundColor Green
    Write-Host "   https://justicedigitalinnovations.sharepoint.com/sites/JDISJCDADataMigration/Documents" -ForegroundColor Cyan
    Write-Host ""
}
catch {
    $stopwatch.Stop()
    Write-Host "========================================" -ForegroundColor Red
    Write-Host "❌ Error Occurred" -ForegroundColor Red
    Write-Host "========================================" -ForegroundColor Red
    Write-Host ""
    Write-Host "Error Message: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host ""
    
    if ($_.Exception.Response) {
        $statusCode = $_.Exception.Response.StatusCode.value__
        Write-Host "HTTP Status Code: $statusCode" -ForegroundColor Yellow
    }
    
    Write-Host ""
    Write-Host "Troubleshooting:" -ForegroundColor Yellow
    Write-Host "  1. Make sure the Azure Function is running (func start)" -ForegroundColor White
    Write-Host "  2. Check local.settings.json has correct credentials" -ForegroundColor White
    Write-Host "  3. Verify the folder path exists in Blob Storage" -ForegroundColor White
    Write-Host "  4. Check function logs for detailed error information" -ForegroundColor White
    Write-Host ""
}
