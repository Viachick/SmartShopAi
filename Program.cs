using Microsoft.EntityFrameworkCore;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.Google;
using SmartShopAi;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
	options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

builder.Services.AddScoped<ShopPlugin>();
builder.Services.AddScoped<ChatService>();
builder.Services.AddHttpClient<KnowledgeService>();
builder.Services.AddSingleton<UserRateGuard>();

// Регистрируем фоновый сервис Telegram-бота
builder.Services.AddHostedService<TelegramBotWorker>();

var apiKey = builder.Configuration["GeminiApiKey"]!;
#pragma warning disable SKEXP0070
builder.Services.AddKernel()
	.AddGoogleAIGeminiChatCompletion(
		modelId: "gemini-3.5-flash-lite",
		apiKey: apiKey,
		apiVersion: GoogleAIVersion.V1_Beta);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
	var knowledge = scope.ServiceProvider.GetRequiredService<KnowledgeService>();
	await knowledge.InitializeKnowledgeBaseAsync();
}

app.MapPost("/api/chat", async (ChatRequest req, ChatService chatService) =>
{
	var sessionId = string.IsNullOrWhiteSpace(req.SessionId) ? "default" : req.SessionId;
	var reply = await chatService.AskAsync(req.Message, sessionId);
	return Results.Ok(new { reply });
});

app.Run();

public record ChatRequest(string Message, string? SessionId = "default");
