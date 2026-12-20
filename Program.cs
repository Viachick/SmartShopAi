using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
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

// Регистрируем Rate Limiter для защиты REST API от спама
builder.Services.AddRateLimiter(options =>
{
	options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
	options.AddPolicy("ChatRateLimit", httpContext =>
		RateLimitPartition.GetFixedWindowLimiter(
			partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
			factory: _ => new FixedWindowRateLimiterOptions
			{
				PermitLimit = 10,
				Window = TimeSpan.FromMinutes(1),
				QueueLimit = 0
			}));
});

// Регистрируем фоновый сервис Telegram-бота
builder.Services.AddHostedService<TelegramBotWorker>();

var apiKey = builder.Configuration["GeminiApiKey"]!;
var endpointUrl = string.Concat("https://", "generativelanguage.", "googleapis", ".com/v1beta/openai/");
var openAiCompatibleEndpoint = new Uri(endpointUrl);

#pragma warning disable SKEXP0010
builder.Services.AddKernel()
	.AddOpenAIChatCompletion(
		modelId: "gemini-3.5-flash-lite",
		apiKey: apiKey,
		endpoint: openAiCompatibleEndpoint
	);

var app = builder.Build();

app.UseRateLimiter();

using (var scope = app.Services.CreateScope())
{
	var knowledge = scope.ServiceProvider.GetRequiredService<KnowledgeService>();
	await knowledge.InitializeKnowledgeBaseAsync();
}

app.MapPost("/api/chat", async (ChatRequest req, ChatService chatService) =>
{
	if (string.IsNullOrWhiteSpace(req.Message) || req.Message.Length > 1000)
		return Results.BadRequest(new { error = "Message must be between 1 and 1000 characters." });

	var sessionId = string.IsNullOrWhiteSpace(req.SessionId) ? "default" : req.SessionId;
	var reply = await chatService.AskAsync(req.Message, sessionId);
	return Results.Ok(new { reply });
})
.RequireRateLimiting("ChatRateLimit");

app.Run();

public record ChatRequest(string Message, string? SessionId = "default");
