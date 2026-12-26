using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Moq;
using SmartShopAi;

namespace SmartShopAi.Tests;

public class ShopAndRateGuardTests
{
	private static AppDbContext CreateInMemoryDb()
	{
		var options = new DbContextOptionsBuilder<AppDbContext>()
			.UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
			.ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
			.Options;

		var db = new AppDbContext(options);

		db.Products.AddRange(
			new Product { Id = 1, Name = "Ноутбук Lenovo IdeaPad 5", Price = 24500m, StockQuantity = 6 },
			new Product { Id = 2, Name = "Монитор Dell UltraSharp 27", Price = 15000m, StockQuantity = 0 }
		);
		db.SaveChanges();

		return db;
	}

	[Fact]
	public async Task CreateOrderAsync_WhenEnoughStock_DeductsStockAndCreatesOrder()
	{
		// Arrange
		await using var db = CreateInMemoryDb();
		var plugin = new ShopPlugin(db);

		// Act — порядок аргументов: (имя клиента, товар, количество)
		var result = await plugin.CreateOrderAsync("Вячеслав", "Lenovo", 2);
		var updatedProduct = await db.Products.FirstAsync(p => p.Id == 1);
		var createdOrder = await db.Orders.FirstOrDefaultAsync();

		// Assert
		Assert.DoesNotContain("failed", result, StringComparison.OrdinalIgnoreCase);
		Assert.Equal(4, updatedProduct.StockQuantity);
		Assert.NotNull(createdOrder);
		Assert.Equal("Вячеслав", createdOrder.CustomerName);
		Assert.Equal(49000m, createdOrder.TotalAmount);
	}

	[Fact]
	public async Task CreateOrderAsync_WhenRequestedQuantityExceedsStock_RejectsOrderAndPreservesStock()
	{
		// Arrange
		await using var db = CreateInMemoryDb();
		var plugin = new ShopPlugin(db);

		// Act
		var result = await plugin.CreateOrderAsync("Вячеслав", "Lenovo", 50);
		var product = await db.Products.FirstAsync(p => p.Id == 1);
		var ordersCount = await db.Orders.CountAsync();

		// Assert
		Assert.Contains("failed", result, StringComparison.OrdinalIgnoreCase);
		Assert.Equal(6, product.StockQuantity);
		Assert.Equal(0, ordersCount);
	}

	[Fact]
	public async Task GetOrderStatusAsync_WhenOrderDoesNotExist_ReturnsNotFoundMessage()
	{
		// Arrange
		await using var db = CreateInMemoryDb();
		var plugin = new ShopPlugin(db);

		// Act
		var result = await plugin.GetOrderStatusAsync(9999);

		// Assert
		Assert.Contains("not found", result, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public void UserRateGuard_BlocksRapidSpamRequestsWithinThreeSeconds()
	{
		// Arrange
		var guard = new UserRateGuard();
		long userId = 123456789;

		// Act
		var firstAttempt = guard.CheckAccess(userId);
		var secondImmediateAttempt = guard.CheckAccess(userId);

		// Assert
		Assert.True(firstAttempt.IsAllowed);
		Assert.False(secondImmediateAttempt.IsAllowed);
		Assert.Contains("3 секунды", secondImmediateAttempt.Reason);
	}

	[Fact]
	public void MoqExample_MockingConfiguration_ReturnsExpectedKeyWithoutRealSecrets()
	{
		// Arrange
		var mockConfig = new Mock<IConfiguration>();
		mockConfig.Setup(c => c["GeminiApiKey"]).Returns("fake-test-key-123");

		// Act
		var apiKey = mockConfig.Object["GeminiApiKey"];

		// Assert
		Assert.Equal("fake-test-key-123", apiKey);
		mockConfig.Verify(c => c["GeminiApiKey"], Times.Once);
	}
}
