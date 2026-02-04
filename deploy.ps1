# MoviePicker Azure Deployment Script
# One-click deployment to Azure Container Instances

Write-Host "Starting MoviePicker deployment to Azure..." -ForegroundColor Cyan

# Configuration
$resourceGroup = "D424_Capstone"
$registryName = "moviepickerappcr"
$containerName = "moviepicker-app"
$imageName = "moviepickerapp:latest"

# Step 1: Build and push Docker image to ACR
Write-Host ""
Write-Host "[1/3] Building Docker image in Azure Container Registry..." -ForegroundColor Yellow
az acr build --registry $registryName --image $imageName --file Dockerfile .

if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: Docker build failed!" -ForegroundColor Red
    exit 1
}

Write-Host "Docker image built successfully" -ForegroundColor Green

# Step 2: Delete existing container if it exists
Write-Host ""
Write-Host "[2/3] Removing existing container (if any)..." -ForegroundColor Yellow
$existing = az container show --resource-group $resourceGroup --name $containerName 2>$null
if ($existing) {
    az container delete --resource-group $resourceGroup --name $containerName --yes
    Write-Host "Existing container removed" -ForegroundColor Green
} else {
    Write-Host "No existing container found" -ForegroundColor Green
}

# Step 3: Deploy new container
Write-Host ""
Write-Host "[3/3] Deploying to Azure Container Instances..." -ForegroundColor Yellow
az container create --resource-group $resourceGroup --file aci-deploy.yaml

if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: Container deployment failed!" -ForegroundColor Red
    exit 1
}

Write-Host "Container deployed successfully" -ForegroundColor Green

# Wait for deployment to fully provision
Write-Host "Waiting for IP address assignment..." -ForegroundColor Yellow
Start-Sleep -Seconds 10

# Get deployment info
Write-Host ""
Write-Host "=== Deployment Complete ===" -ForegroundColor Cyan

$fqdn = az container show --resource-group $resourceGroup --name $containerName --query "ipAddress.fqdn" --output tsv 2>$null
$ip = az container show --resource-group $resourceGroup --name $containerName --query "ipAddress.ip" --output tsv 2>$null

if ([string]::IsNullOrWhiteSpace($fqdn)) {
    Write-Host "Warning: Could not retrieve FQDN" -ForegroundColor Yellow
} else {
    Write-Host "Application URL: http://${fqdn}:8080" -ForegroundColor Green
}

if ([string]::IsNullOrWhiteSpace($ip)) {
    Write-Host "Warning: Could not retrieve IP address" -ForegroundColor Yellow
} else {
    Write-Host "Direct IP: http://${ip}:8080" -ForegroundColor Green
}
Write-Host ""
Write-Host "Waiting 10 seconds for container to start..." -ForegroundColor Yellow
Start-Sleep -Seconds 10

# Test endpoint
Write-Host "Testing endpoint..." -ForegroundColor Yellow
try {
    $response = Invoke-WebRequest -Uri "http://${ip}:8080" -UseBasicParsing -TimeoutSec 10 -ErrorAction Stop
    Write-Host "Application is responding (HTTP $($response.StatusCode))" -ForegroundColor Green
} catch {
    Write-Host "Application may still be starting up. Check manually at http://${ip}:8080" -ForegroundColor Yellow
    Write-Host "Or check logs with: az container logs --resource-group $resourceGroup --name $containerName" -ForegroundColor Gray
}

Write-Host ""
Write-Host "Deployment script completed!" -ForegroundColor Cyan
