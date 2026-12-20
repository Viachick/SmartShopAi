using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SmartShopAi;

public class TelegramBotWorker(
	IConfiguration config,
	IServiceScopeFactory scopeFactory,
	UserRateGuard rateGuard) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		var token = config["TelegramBotToken"];
		if (string.IsNullOrWhiteSpace(token)) return;

		var botClient = new TelegramBotClient(token);

		botClient.StartReceiving(
			updateHandler: HandleUpdateAsync,
			errorHandler: (_, ex, _) =>
			{
				Console.WriteLine($"Ошибка Telegram: {ex.Message}");
				return Task.CompletedTask;
			},
			receiverOptions: new ReceiverOptions { AllowedUpdates = [UpdateType.Message] },
			cancellationToken: stoppingToken
		);

		await Task.Delay(Timeout.Infinite, stoppingToken);
	}

	private async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken ct)
	{
		if (update.Message is not { Text: { } messageText } message) return;

		var chatId = message.Chat.Id;

		// 1. Защита от слишком длинных сообщений (экономия токенов)
		if (messageText.Length > 1000)
		{
			await bot.SendMessage(chatId, "⚠️ Сообщение слишком длинное (максимум 1000 символов). Пожалуйста, сформулируйте вопрос короче.", cancellationToken: ct);
			return;
		}

		// 2. Проверка анти-спам кулдауна (3 сек) и суточного лимита (30 запросов)
		var access = rateGuard.CheckAccess(chatId);
		if (!access.IsAllowed)
		{
			await bot.SendMessage(chatId, access.Reason, cancellationToken: ct);
			return;
		}

		// Показываем статус «печатает...» в Telegram, пока ИИ думает
		await bot.SendChatAction(chatId, ChatAction.Typing, cancellationToken: ct);

		try
		{
			// Создаем отдельный DI-scope для работы с DbContext и ChatService
			using var scope = scopeFactory.CreateScope();
			var chatService = scope.ServiceProvider.GetRequiredService<ChatService>();

			var reply = await chatService.AskAsync(messageText, $"tg_{chatId}");
			await bot.SendMessage(chatId, reply, cancellationToken: ct);
		}
		catch (Exception ex)
		{
			await bot.SendMessage(chatId, $"Произошла ошибка: {ex.Message}", cancellationToken: ct);
		}
	}
}
