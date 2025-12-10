# Azure Function Test - cURL Examples

## Test your deployed Azure Function using cURL

Replace the placeholders:
- YOUR_FUNCTION_URL: Your function app URL (e.g., https://your-app.azurewebsites.net/api/ProcessBlobFiles)
- YOUR_FUNCTION_KEY: Your function key from Azure Portal
- YOUR_FOLDER_PATH: The blob folder path to test

### PowerShell cURL:
```powershell
$url = "YOUR_FUNCTION_URL"
$key = "YOUR_FUNCTION_KEY"
$body = '{"blobFolderPath":"YOUR_FOLDER_PATH"}'

Invoke-RestMethod -Uri "$url" -Method Post -Headers @{"x-functions-key"=$key} -Body $body -ContentType "application/json"
```

### Quick One-Liner (PowerShell):
```powershell
Invoke-RestMethod -Uri "YOUR_FUNCTION_URL" -Method Post -Headers @{"x-functions-key"="YOUR_FUNCTION_KEY"} -Body '{"blobFolderPath":"YOUR_FOLDER_PATH"}' -ContentType "application/json"
```

### Using curl.exe (Windows):
```bash
curl -X POST "YOUR_FUNCTION_URL" ^
  -H "x-functions-key: YOUR_FUNCTION_KEY" ^
  -H "Content-Type: application/json" ^
  -d "{\"blobFolderPath\":\"YOUR_FOLDER_PATH\"}"
```

## How to get your Function URL and Key:

1. **Function URL**: Go to Azure Portal → Your Function App → Functions → ProcessBlobFiles → Get Function URL
2. **Function Key**: The URL already includes the code parameter, OR go to Function Keys to copy it separately

## Example Test:
```powershell
Invoke-RestMethod -Uri "https://myapp.azurewebsites.net/api/ProcessBlobFiles?code=abc123..." -Method Post -Body '{"blobFolderPath":"CaseDocs/test"}' -ContentType "application/json"
```
