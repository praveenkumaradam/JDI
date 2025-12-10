# Test Azure Function deployed in Azure Portal
# This bypasses the portal's test UI which has the "Failed to fetch" error

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Azure Function Test (Deployed)" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Azure Function Configuration
$functionUrl = Read-Host "Enter your Azure Function URL (e.g., https://your-function-app.azurewebsites.net/api/ProcessBlobFiles)"
$functionKey = Read-Host "Enter your Function Key or Host Key" -AsSecureString
$functionKeyPlainText = [System.Runtime.InteropServices.Marshal]::PtrToStringAuto([System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($functionKey))

Write-Host ""
$testFolderPath = Read-Host "Enter the Blob folder path to test (e.g., CaseDocs/0770001438/Subpoena)"

if ([string]::IsNullOrWhiteSpace($testFolderPath)) {
    Write-Host "❌ Error: Folder path cannot be empty" -ForegroundColor Red
    exit
}

Write-Host ""
Write-Host "Configuration:" -ForegroundColor Yellow
Write-Host "  Function URL: $functionUrl" -ForegroundColor White
Write-Host "  Folder Path:  $testFolderPath" -ForegroundColor White
Write-Host ""

# Prepare request
$headers = @{
    "x-functions-key" = $functionKeyPlainText
    "Content-Type" = "application/json"
}

$body = @{
    blobFolderPath = $testFolderPath
} | ConvertTo-Json

Write-Host "⏳ Sending request to Azure Function..." -ForegroundColor Yellow
Write-Host ""

$stopwatch = [System.Diagnostics.Stopwatch]::StartNew()

try {
    $response = Invoke-RestMethod -Uri $functionUrl -Method Post -Headers $headers -Body $body -ContentType "application/json" -TimeoutSec 300
    
    $stopwatch.Stop()
    
    Write-Host "========================================" -ForegroundColor Green
    Write-Host "✅ Response Received" -ForegroundColor Green
    Write-Host "========================================" -ForegroundColor Green
    Write-Host ""
    Write-Host "Status:          " -NoNewline
    Write-Host $response.status -ForegroundColor $(if($response.status -eq "Success"){"Green"}elseif($response.status -eq "PartialSuccess"){"Yellow"}else{"Red"})
    Write-Host "Message:         " -NoNewline; Write-Host $response.message -ForegroundColor White
    Write-Host "Folder Path:     " -NoNewline; Write-Host $response.folderPath -ForegroundColor White
    Write-Host ""
    Write-Host "--- File Statistics ---" -ForegroundColor Cyan
    Write-Host "Files Found:     " -NoNewline; Write-Host $response.filesCount -ForegroundColor White
    Write-Host "Files Processed: " -NoNewline; Write-Host $response.filesProcessed -ForegroundColor $(if($response.filesProcessed -gt 0){"Green"}else{"Gray"})
    Write-Host "Files Failed:    " -NoNewline; Write-Host $response.filesFailed -ForegroundColor $(if($response.filesFailed -gt 0){"Red"}else{"Green"})
    Write-Host ""
    Write-Host "Execution Time:  " -NoNewline; Write-Host "$($stopwatch.Elapsed.TotalSeconds) seconds" -ForegroundColor Cyan
    
    # Show failed files if any
    if ($response.filesFailed -gt 0 -and $response.failedFiles) {
        Write-Host ""
        Write-Host "--- Failed Files ---" -ForegroundColor Red
        foreach ($failedFile in $response.failedFiles) {
            Write-Host "  ❌ $($failedFile.fileName)" -ForegroundColor Red
            Write-Host "     Status: $($failedFile.status)" -ForegroundColor Yellow
            Write-Host "     Error:  $($failedFile.errorMessage)" -ForegroundColor Gray
        }
    }
    
    Write-Host ""
    Write-Host "========================================" -ForegroundColor Green
    Write-Host ""
    
} catch {
    $stopwatch.Stop()
    
    Write-Host "========================================" -ForegroundColor Red
    Write-Host "❌ Error" -ForegroundColor Red
    Write-Host "========================================" -ForegroundColor Red
    Write-Host ""
    Write-Host "Error Message: " -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor White
    Write-Host ""
    
    if ($_.Exception.Response) {
        Write-Host "Status Code: $($_.Exception.Response.StatusCode.value__)" -ForegroundColor Yellow
        
        try {
            $reader = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
            $responseBody = $reader.ReadToEnd()
            $reader.Close()
            
            Write-Host ""
            Write-Host "Response Body:" -ForegroundColor Yellow
            Write-Host $responseBody -ForegroundColor White
        } catch {
            # Ignore if can't read response
        }
    }
    
    Write-Host ""
    Write-Host "Execution Time: $($stopwatch.Elapsed.TotalSeconds) seconds" -ForegroundColor Cyan
    Write-Host ""
}
