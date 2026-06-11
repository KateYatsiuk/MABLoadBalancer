Write-Host "?? Starting MAB Load Balancer System" -ForegroundColor Green
Write-Host "====================================" -ForegroundColor Green

# Start workers
Write-Host "Starting Fast Worker on port 5001..." -ForegroundColor Yellow
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd MABLoadBalancer.Workers; `$env:ASPNETCORE_URLS='http://localhost:5001'; `$env:WorkerName='Fast Worker'; `$env:WorkerDelay__Min='50'; `$env:WorkerDelay__Max='100'; dotnet run"

Write-Host "Starting Medium Worker on port 5002..." -ForegroundColor Yellow
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd MABLoadBalancer.Workers; `$env:ASPNETCORE_URLS='http://localhost:5002'; `$env:WorkerName='Medium Worker'; `$env:WorkerDelay__Min='200'; `$env:WorkerDelay__Max='300'; dotnet run"

Write-Host "Starting Slow Worker on port 5003..." -ForegroundColor Yellow
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd MABLoadBalancer.Workers; `$env:ASPNETCORE_URLS='http://localhost:5003'; `$env:WorkerName='Slow Worker'; `$env:WorkerDelay__Min='500'; `$env:WorkerDelay__Max='1000'; dotnet run"

# Wait for workers to start
Start-Sleep -Seconds 3

# Start API
Write-Host "Starting Load Balancer API on port 5000..." -ForegroundColor Yellow
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd MABLoadBalancer.API; dotnet run"

Write-Host ""
Write-Host "? All services started!" -ForegroundColor Green
Write-Host "====================================" -ForegroundColor Green
Write-Host "Load Balancer API: http://localhost:5000" -ForegroundColor Cyan
Write-Host "Swagger UI: http://localhost:5000/swagger" -ForegroundColor Cyan
Write-Host "Fast Worker: http://localhost:5001" -ForegroundColor Cyan
Write-Host "Medium Worker: http://localhost:5002" -ForegroundColor Cyan
Write-Host "Slow Worker: http://localhost:5003" -ForegroundColor Cyan
Write-Host ""
Write-Host "Close all PowerShell windows to stop the services" -ForegroundColor Yellow