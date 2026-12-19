using Microsoft.EntityFrameworkCore;

namespace SmartShopAi;

public class ChatMessage
{
	public int Id { get; set; }
	public string SessionId { get; set; } = "default"; // Идентификатор диалога
	public string Role { get; set; } = string.Empty;
	public string Content { get; set; } = string.Empty;
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Product
{
	public int Id { get; set; }
	public string Name { get; set; } = string.Empty;
	public decimal Price { get; set; }
	public int StockQuantity { get; set; }
}

public class Order
{
	public int Id { get; set; }
	public string CustomerName { get; set; } = string.Empty;
	public string Status { get; set; } = string.Empty;
	public decimal TotalAmount { get; set; }
}

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
	public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
	public DbSet<Product> Products => Set<Product>();
	public DbSet<Order> Orders => Set<Order>();

	// Заполняем базу начальными тестовыми данными при миграции
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<Product>().HasData(
			new Product { Id = 1, Name = "Ноутбук Lenovo IdeaPad 5", Price = 24500, StockQuantity = 7 },
			new Product { Id = 2, Name = "Беспроводная мышь Logitech MX Master", Price = 3800, StockQuantity = 15 },
			new Product { Id = 3, Name = "Монитор Dell 27 UltraSharp", Price = 14200, StockQuantity = 0 }
		);

		modelBuilder.Entity<Order>().HasData(
			new Order { Id = 101, CustomerName = "Александр", Status = "Передан курьеру", TotalAmount = 24500 },
			new Order { Id = 102, CustomerName = "Елена", Status = "Ожидает оплаты", TotalAmount = 3800 }
		);
	}
}
