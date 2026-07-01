# ScaleMart

A comprehensive microservices-based e-commerce platform built with .NET and Docker, featuring API Gateway, multiple microservices, and integrated AI capabilities.

## 📋 Project Overview

ScaleMart is an event-driven microservices architecture that includes:
- **API Gateway**: YARP (Yet Another Reverse Proxy) API Gateway for request routing
- **Microservices**: Catalog, Basket, Ordering, Discount, and Management services
- **Authentication**: Keycloak integration for identity management
- **Messaging**: MassTransit for asynchronous communication
- **Web Application**: ASP.NET Core shopping web interface

## 🏗️ Architecture

```
┌─────────────────────────────────────────────────────┐
│         Yarp API Gateway                            │
└─────────────────────────────────────────────────────┘
         ↓         ↓         ↓         ↓
    ┌────────┐ ┌────────┐ ┌────────┐ ┌────────┐
    │Catalog │ │Basket  │ │Ordering│ │Discount│
    │Service │ │Service │ │Service │ │Service │
    └────────┘ └────────┘ └────────┘ └────────┘
         ↓         ↓         ↓         ↓
    ┌─────────────────────────────────────────┐
    │    MassTransit Message Bus               │
    └─────────────────────────────────────────┘
```

## 🚀 Getting Started

### Prerequisites
- .NET 8.0 or higher
- Docker & Docker Compose
- Git

### Setup Instructions

1. **Clone the repository**
   ```bash
   git clone <repository-url>
   cd eSaheel
   ```

2. **Build the solution**
   ```bash
   dotnet build ScaleMart.sln
   ```

3. **Running with Docker Compose**
   ```bash
   docker-compose up -d
   ```

4. **Running locally**
   ```bash
   dotnet run --project ApiGateways/YarpApiGateway/YarpApiGateway.csproj
   ```

## 🔑 GitHub Models API Key Setup

To use AI features with GitHub Models, follow these steps:

### Step 1: Create a Personal Access Token (PAT)
1. Go to [GitHub Settings - Tokens](https://github.com/settings/tokens)
2. Click **"Generate new token"** → **"Generate new token (classic)"**
3. Give it a descriptive name (e.g., "GitHub Models API")
4. Set **Expiration** as needed (Recommended: 90 days)
5. Under **Select scopes**, check:
   - `repo` (Full control of private repositories)
   - `read:user` (Read user profile data)
6. Click **"Generate token"** and **copy the token immediately** (you won't see it again)

### Step 2: Store the API Key Securely
Create or update your `appsettings.Local.json` file in the root directory:

```json
{
  "AiSettings": {
    "GitHubModels": {
      "ApiKey": "your-github-pat-token-here",
      "Model": "gpt-4o-mini",
      "Endpoint": "https://models.inference.ai.azure.com"
    }
  }
}
```

### Step 3: Environment Variables (Alternative)
If using environment variables instead:
```bash
# Windows (PowerShell)
$env:GITHUB_MODELS_API_KEY="your-github-pat-token-here"

# Linux/macOS (Bash)
export GITHUB_MODELS_API_KEY="your-github-pat-token-here"
```

### Step 4: Add to your configuration
Update your `Program.cs` or service configuration:
```csharp
var apiKey = configuration["AiSettings:GitHubModels:ApiKey"];
var model = configuration["AiSettings:GitHubModels:Model"];
```

## 📁 Project Structure

```
ScaleMart/
├── ApiGateways/          # YARP API Gateway
├── Services/             # Microservices
│   ├── Basket/
│   ├── Catalog/
│   ├── Discount/
│   ├── Management/
│   └── Ordering/
├── WebApps/              # Web applications
│   └── Shopping.Web/
├── BuildingBlocks/       # Shared libraries
├── Keycloak/             # Authentication services
├── AppHost/              # Service host configuration
└── docker-compose.yml    # Docker orchestration
```

## 🔐 Security Notes

- **Never commit** `appsettings.Local.json` to version control
- Add `appsettings.Local.json` to `.gitignore`
- Use secure storage for API keys in production (Azure Key Vault, AWS Secrets Manager, etc.)
- Rotate your GitHub PAT tokens regularly
- Use least-privilege scopes when creating tokens

## 📝 Configuration Files

- `appsettings.json` - Default configuration
- `appsettings.Development.json` - Development-specific settings
- `appsettings.Local.json` - Local machine settings (git-ignored)
- `docker-compose.yml` - Docker services configuration

## 🛠️ Development

### Run Tests
```bash
dotnet test ScaleMart.sln
```

### Code Style
The project uses .NET conventions. Follow C# coding guidelines and use code analyzers.

## 📖 API Documentation

Once running, access:
- **API Gateway**: `http://localhost:3000`
- **Swagger UI**: `http://localhost:3000/swagger`

## 🐛 Troubleshooting

### API Key Not Working
1. Verify the token is valid and not expired
2. Check that required scopes are enabled
3. Ensure the API key is in the correct configuration file

### Docker Issues
```bash
# Clean up containers
docker-compose down -v

# Rebuild images
docker-compose build --no-cache

# Start fresh
docker-compose up -d
```

## 📚 Resources

- [GitHub Models Documentation](https://github.com/marketplace/models)
- [.NET Microservices Guide](https://docs.microsoft.com/dotnet/architecture/microservices/)
- [MassTransit Documentation](https://masstransit.io/)
- [Keycloak Documentation](https://www.keycloak.org/documentation)


## 👥 Contributing

Contributions are welcome! Please follow the existing code style and create pull requests with clear descriptions.

## 📞 Support

For issues and questions, please create an issue in the repository.