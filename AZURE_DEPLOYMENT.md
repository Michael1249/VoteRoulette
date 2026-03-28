# D424 Task 4: Cloud Deployment

## A. Cloud Deployment

### A1. Justification for Cloud Solution Provider

I selected **Azure Container Instances** for deploying the MoviePicker application because I was more familiar with Azure than AWS. 

### A2. Container Image Implementation

**Docker Image Creation:**

The application was containerized using a multi-stage Dockerfile:

```dockerfile
# Build stage - .NET 9.0 SDK for compilation
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["MoviePickerApp.csproj", "./"]
RUN dotnet restore
COPY . .
RUN dotnet build -c Release -o /app/build
RUN dotnet publish -c Release -o /app/publish

# Runtime stage - ASP.NET 9.0 runtime (smaller image)
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "MoviePickerApp.dll"]
```

**Image Registry:**

Images are built and stored in Azure Container Registry (moviepickerappcr.azurecr.io) using Azure CLI:

```powershell
az acr build --registry moviepickerappcr --image moviepickerapp:latest --file Dockerfile .
```

<div style="page-break-before: always;"></div>

**Deployment Configuration:**

The container is deployed to ACI via YAML configuration (aci-deploy.yaml):

- **Image Source**: moviepickerappcr.azurecr.io/moviepickerapp:latest
- **Resources**: 1 vCPU, 1.5 GB memory
- **Networking**: Public IP with DNS label (moviepicker-wgu.eastus.azurecontainer.io)
- **Environment Variables**: TmdbApiKey, ConnectionStrings__DefaultConnection
- **Persistent Storage**: Azure File Share mounted at /app/data for SQLite database

**Automated Deployment:**

The repository includes `deploy.ps1`, a one-click PowerShell script that automates the entire deployment process:

1. Builds Docker image in Azure Container Registry
2. Removes existing container instance
3. Deploys new container with updated configuration
4. Verifies deployment and displays application URLs

Run the automated deployment:
```powershell
.\deploy.ps1
```

Or deploy manually:
```powershell
az container create --resource-group D424_Capstone --file aci-deploy.yaml
```

**Running Application:**

- URL: http://moviepicker-wgu.eastus.azurecontainer.io:8080
- IP: 74.179.250.220
- Status: Running with persistent database storage

---

<div style="page-break-before: always;"></div>

## B. Project Export

**Repository Archive:** `d424-capstone-export.zip` (submitted as attachment)

The included `deploy.ps1` script automates the complete deployment process. To use:

1. Ensure Azure CLI is installed and authenticated
2. Configure aci-deploy.yaml with your credentials (use aci-deploy.template.yaml as reference)
3. Run: `.\deploy.ps1`

The script will build the image, deploy to Azure Container Instances, and verify the application is running.

---

## C. Video Demonstration

**Panopto Recording:** https://wgu.hosted.panopto.com/Panopto/Pages/Viewer.aspx?id=e9f2f083-b0d5-4f76-8ed2-b3e7008e2747