using Microsoft.EntityFrameworkCore;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.Google;

namespace SmartShopAi;

public class ChatService(
	IChatCompletionService ai,
	Kernel kernel,
	ShopPlugin shopPlugin,
	KnowledgeService knowledge,
	AppDbContext db)
{
	public async Task<string> AskAsync(string message, string sessionId)
	{
		if (!kernel.Plugins.Contains("Shop"))
		{
			kernel.Plugins.AddFromObject(shopPlugin, "Shop");
		}

		db.ChatMessages.Add(new ChatMessage { SessionId = sessionId, Role = "user", Content = message });
		await db.SaveChangesAsync();

		var relevantRules = await knowledge.SearchRelevantRuleAsync(message);
		var knowledgeBlock = string.IsNullOrWhiteSpace(relevantRules)
			? ""
			: $"\n\nАктуальные правила магазина из базы знаний:\n{relevantRules}";

		var chatHistory = new ChatHistory(
			"Ты вежливый ИИ-консультант интернет-магазина SmartShop. " +
			"Используй доступные функции для проверки наличия товаров, статусов заказов и оформления новых заказов. " +
			"Если клиент хочет оформить заказ, но не назвал своё имя — обязательно сначала вежливо уточни его имя. " +
			"Если клиент спрашивает о возврате, доставке или гарантии — отвечай строго на основе правил из базы знаний ниже. " +
			"Отвечай на русском языке, кратко и по делу." + knowledgeBlock);

		var recentMessages = await db.ChatMessages
			.Where(m => m.SessionId == sessionId)
			.OrderByDescending(m => m.Id)
			.Take(10)
			.OrderBy(m => m.Id)
			.ToListAsync();

		foreach (var msg in recentMessages)
		{
			if (msg.Role == "user") chatHistory.AddUserMessage(msg.Content);
			else chatHistory.AddAssistantMessage(msg.Content);
		}

		var settings = new GeminiPromptExecutionSettings
		{
			ToolCallBehavior = GeminiToolCallBehavior.AutoInvokeKernelFunctions,
			MaxTokens = 600
		};

		var response = await ai.GetChatMessageContentAsync(chatHistory, settings, kernel);

		var functionCalls = FunctionCallContent.GetFunctionCalls(response).ToList();
		if (functionCalls.Count > 0)
		{
			var toolResults = new List<string>();
			foreach (var call in functionCalls)
			{
				var result = await call.InvokeAsync(kernel);
				toolResults.Add($"Результат функции {call.FunctionName}: {result.Result}");
			}

			chatHistory.AddUserMessage(
				"Системные данные из базы MySQL по твоему запросу:\n" +
				string.Join("\n", toolResults) +
				"\nСформулируй на основе этих данных вежливый ответ для клиента.");

			response = await ai.GetChatMessageContentAsync(chatHistory, settings, kernel);
		}

		var replyText = response.Content ?? "Не удалось получить ответ.";

		db.ChatMessages.Add(new ChatMessage { SessionId = sessionId, Role = "assistant", Content = replyText });
		await db.SaveChangesAsync();

		return replyText;
	}
}
