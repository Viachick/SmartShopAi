using System.Collections.Concurrent;

namespace SmartShopAi;

public class UserRateGuard
{
	private readonly ConcurrentDictionary<long, (DateTime LastRequest, int DailyCount, DateOnly Date)> _users = new();

	public (bool IsAllowed, string Reason) CheckAccess(long chatId)
	{
		var now = DateTime.UtcNow;
		var today = DateOnly.FromDateTime(now);

		var state = _users.GetOrAdd(chatId, _ => (DateTime.MinValue, 0, today));

		if (state.Date != today)
			state = (DateTime.MinValue, 0, today);

		if ((now - state.LastRequest).TotalSeconds < 3)
			return (false, "⏳ Пожалуйста, не отправляйте сообщения так быстро. Подождите 3 секунды.");

		if (state.DailyCount >= 30)
			return (false, "🚫 Вы достигли суточного лимита вопросов к ИИ-консультанту (30 в день). Попробуйте завтра.");

		_users[chatId] = (now, state.DailyCount + 1, today);
		return (true, string.Empty);
	}
}
