# SmartShop AI Assistant (.NET + Semantic Kernel + RAG)

An enterprise-ready AI customer support and order management assistant built with **ASP.NET Core (Minimal API)**, **Microsoft Semantic Kernel**, **MySQL**, and **Qdrant** vector database, featuring a **Telegram Bot** interface.

## Key Features

- **Autonomous AI Agent (Function Calling):** Dynamically queries product catalog stock, checks order statuses, and creates new customer orders in **MySQL** using transactional **Entity Framework Core** operations.
- **Knowledge Base Search (RAG):** Indexes store policies (returns, warranty, shipping) into **Qdrant** vector database using text embeddings to provide accurate, hallucination-free answers.
- **Multi-Session Context Memory:** Isolates conversation history per user/chat session (`SessionId`) in MySQL.
- **Telegram Bot Integration:** Runs a background polling worker (`BackgroundService`) for instant interaction via Telegram.
- **Containerized Infrastructure:** Includes `docker-compose.yml` for one-command deployment of MySQL and Qdrant.

## Tech Stack

- **Backend:** C#, .NET 10, ASP.NET Core Minimal APIs
- **AI Orchestration:** Microsoft Semantic Kernel, Google Gemini API (LLM & Embeddings)
- **Databases:** MySQL (Entity Framework Core / Pomelo), Qdrant Vector Database
- **Messaging:** Telegram.Bot SDK
- **DevOps:** Docker, Docker Compose

## Quick Start

1. **Start infrastructure (MySQL & Qdrant):**
   ```bash
   docker-compose up -d
   ```

2. **Configure API keys using .NET User Secrets:**
   ```bash
   dotnet user-secrets set "GeminiApiKey" "YOUR_GEMINI_API_KEY"
   dotnet user-secrets set "TelegramBotToken" "YOUR_TELEGRAM_BOT_TOKEN"
   ```

3. **Apply EF Core migrations & run the app:**
   ```bash
   dotnet ef database update
   dotnet run
   ```
