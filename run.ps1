# Starts the whole stack and opens the Swagger page in the browser.
$url = 'http://localhost:8080'

docker compose up -d --build --wait
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host 'Waiting for the API...'
foreach ($attempt in 1..60) {
    try {
        Invoke-WebRequest "$url/health" -UseBasicParsing -TimeoutSec 2 | Out-Null
        Start-Process "$url/swagger"
        Write-Host "Ready: $url/swagger (stop with 'docker compose down')"
        exit 0
    }
    catch {
        Start-Sleep -Seconds 1
    }
}

Write-Error "The API did not become ready. Check 'docker compose logs api'."
exit 1
