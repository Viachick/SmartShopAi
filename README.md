# SmartShop AI Assistant (.NET 10 + Semantic Kernel + RAG)
![.NET Build & Test](https://github.com/Viachick/SmartShopAi/actions/workflows/dotnet.yml/badge.svg)


An enterprise-ready AI customer support and order management assistant built with **ASP.NET Core (Minimal API)**, **Microsoft Semantic Kernel**, **MySQL**, and **Qdrant** vector database, featuring a **Telegram Bot** interface, **PDF RAG ingestion**, and **multi-tier rate limiting**.

## Key Features

- **Autonomous AI Agent (Function Calling):** Dynamically queries product catalog stock, checks order statuses, and creates new customer orders in **MySQL** using transactional **Entity Framework Core** operations.
- **PDF & Text Knowledge Base Search (RAG):** Parses `.pdf` documents (via **PdfPig**) and `.txt` policies, splits text using **sliding-window chunking with overlap**, and indexes vectors into **Qdrant** with metadata (`source` file & `page` number) for accurate, source-cited answers.
- **Cost & Abuse Protection (Rate Limiting):** Built-in 3-tier budget guard (`UserRateGuard` anti-spam cooldown, daily per-user request quotas, input message length limits, and LLM `MaxTokens` caps).
- **Multi-Session Context Memory:** Isolates conversation history per user/chat session (`SessionId`) in MySQL.
- **Telegram Bot Integration:** Runs a background polling worker (`BackgroundService`) for instant interaction via Telegram.
- **Production-Ready Containerization:** Includes multi-stage `Dockerfile` and `docker-compose.yml` for one-command deployment of the application, MySQL, and Qdrant.

## Tech Stack

- **Backend:** C#, .NET 10, ASP.NET Core Minimal APIs
- **AI Orchestration:** Microsoft Semantic Kernel, Google Gemini API (OpenAI-compatible endpoint & Embeddings)
- **Document Processing:** UglyToad.PdfPig (PDF text extraction & chunking)
- **Databases:** MySQL (Entity Framework Core / Pomelo), Qdrant Vector Database
- **Messaging:** Telegram.Bot SDK
- **Testing:** xUnit, Moq, EF Core In-Memory Database
- **DevOps:** Docker, Docker Compose

## Local Development (Quick Start)

1. **Start databases (MySQL & Qdrant):**
   ```bash
   docker compose up -d mysql qdrant
   ```

2. **Configure API keys using .NET User Secrets:**
   ```bash
   dotnet user-secrets set "GeminiApiKey" "YOUR_GEMINI_API_KEY"
   dotnet user-secrets set "TelegramBotToken" "YOUR_TELEGRAM_BOT_TOKEN"
   ```

3. **Apply EF Core migrations, run tests & start the app:**
   ```bash
   dotnet ef database update
   dotnet test
   dotnet run
   ```

## Production Deployment (Linux VPS / Docker)

To deploy the entire stack (ASP.NET Core app, MySQL, and Qdrant) on a server:

1. **Create an `.env` file from the template:**
   ```bash
   cp .env.example .env
   ```
   *(Fill in `DB_PASSWORD`, `GEMINI_API_KEY`, and `TELEGRAM_BOT_TOKEN`).*

2. **Build and start all containers in the background:**
   ```bash
   docker compose up -d --build
   ```
