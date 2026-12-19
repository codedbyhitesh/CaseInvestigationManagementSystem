# CaseNexus — Case Investigation Management System

A web-based enterprise-inspired investigation 
and compliance platform built with ASP.NET Core MVC.

## Tech Stack
- ASP.NET Core MVC (.NET 8)
- PostgreSQL + Npgsql
- Repository Pattern + Dependency Injection
- SignalR (Real-time Notifications)
- Kendo Grid + jQuery/AJAX
- Chart.js Dashboard
- Bootstrap 5

## Features
- Role-based access (Admin/Investigator/User)
- Multi-stage case workflow
  (Open → InReview → Resolved → Closed)
- Complete audit trail
- SLA breach detection
- Real-time SignalR notifications
- Document evidence management
- Analytics dashboard (Chart.js)
- Investigation timeline

## Setup Instructions

### Prerequisites
- .NET 8 SDK
- PostgreSQL
- Visual Studio / VS Code

### Database Setup

The EF Core initial migration creates the tables used by the raw SQL repositories:
`"Users"`, `"Cases"`, `"Comments"`, `"Documents"`, and `"Audits"`.
The repository queries use quoted PostgreSQL identifiers so their casing matches the migration exactly.

1. Create a PostgreSQL database, either locally or with a hosted PostgreSQL provider.
2. Configure the connection string with .NET User Secrets (do not put credentials in tracked JSON files):

```powershell
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=YOUR_DATABASE;Username=YOUR_USERNAME;Password=YOUR_NEW_PASSWORD"
```

3. Install the EF Core CLI tool if it is not already installed:

```powershell
dotnet tool install --global dotnet-ef --version 8.0.34
```

4. Apply the migration:

```powershell
dotnet ef database update
```

### Run Project
```bash
dotnet restore
dotnet run
```

## User accounts
Register a regular user from the UI. The migration does not seed admin or investigator accounts; provision those roles separately in a trusted development environment.

## Security and evidence storage

New uploads are stored under `private-uploads/` outside the public web root. Do not commit real case evidence. The demo is not production-hardened; protected document retrieval, persistence and retention policies require further implementation.

## Docker (Local)
1. Create a local `.env` file by copying `.env.example` and replace `CHANGE_ME` with your PostgreSQL password.
2. Start everything:
   ```bash
   docker compose up --build
   ```
3. Open the app at: `http://localhost:8080`
4. PostgreSQL is available at: `localhost:5433` (inside Docker network it uses the host name `db`).

Apply the EF Core migrations before using database-backed features. When connecting from the host use the published port 5433; the application container must use `db:5432` in its connection string.

## GitHub issue preview integration

Authenticated Admin, Investigator, and User sessions can preview metadata for a public GitHub issue from the `/GitHub/IssuePreview` page. The server validates issue URLs and reads issue title, state, labels, author, and update time from GitHub's REST API. This is read-only: it does not create or change GitHub issues, store tokens, or persist issue links. Unauthenticated public API rate limits apply.

## CI/CD (GitHub Actions)

The `postgres-smoke.yml` workflow runs on pull requests and pushes to `main`. It builds the application, applies EF Core migrations to a disposable PostgreSQL service, and checks registration, login, case creation, audit records, role restrictions, case ownership and CSRF rejection. No local Docker or PostgreSQL installation is needed to run this CI check.

This repo includes a pipeline that builds your Docker image, pushes it to Azure Container Registry (ACR), and deploys to an Azure Web App for Containers:
`.github/workflows/ci-cd-azure.yml`

Add these GitHub repository secrets:
- `AZURE_CLIENT_ID`
- `AZURE_TENANT_ID`
- `AZURE_SUBSCRIPTION_ID`
- `AZURE_CLIENT_SECRET`
- `AZURE_ACR_NAME` (e.g., `myappacr`)
- `AZURE_RESOURCE_GROUP`
- `AZURE_WEBAPP_NAME`
- `AZURE_CONNECTIONSTRING` (set to `Server=db;Port=5432;Database=SmartEmployeeDB;Username=postgres;Password=...;Include Error Detail=true;`)

The Azure deployment workflow is manually triggered (`workflow_dispatch`). A separate main-branch CI workflow builds and publishes a Docker image. Azure hosting is optional and may incur charges.

## Azure (Web App for Containers)
Example CLI flow (adjust names):
```bash
az login

RESOURCE_GROUP="caseinvestigation-rg"
LOCATION="eastus"
ACR_NAME="caseinvestigationacr"
WEBAPP_NAME="caseinvestigation-webapp"
PLAN_NAME="caseinvestigation-plan"

az group create --name "$RESOURCE_GROUP" --location "$LOCATION"
az acr create --resource-group "$RESOURCE_GROUP" --name "$ACR_NAME" --sku Basic

az appservice plan create \
  --name "$PLAN_NAME" \
  --resource-group "$RESOURCE_GROUP" \
  --sku B1 \
  --is-linux

# Create the Web App (pipeline will set the container image + app settings)
az webapp create \
  --name "$WEBAPP_NAME" \
  --resource-group "$RESOURCE_GROUP" \
  --plan "$PLAN_NAME" \
  --deployment-container-image-name "mcr.microsoft.com/dotnet/aspnet:8.0"
```

After that, set the GitHub secrets listed in the CI/CD section and trigger the workflow.

To create the credentials for GitHub Actions, you can run:
```bash
SP_NAME="caseinvestigation-cicd-sp"
az ad sp create-for-rbac \
  --name "$SP_NAME" \
  --role Contributor \
  --scopes "$(az group show -n "$RESOURCE_GROUP" --query id -o tsv)" \
  --sdk-auth
```

Then paste these into GitHub secrets:
- `clientId` -> `AZURE_CLIENT_ID`
- `clientSecret` -> `AZURE_CLIENT_SECRET`
- `tenantId` -> `AZURE_TENANT_ID`
- `subscriptionId` -> `AZURE_SUBSCRIPTION_ID`

Note: you must provide a reachable PostgreSQL connection string in `AZURE_CONNECTIONSTRING` (this pipeline does not provision the database for you).