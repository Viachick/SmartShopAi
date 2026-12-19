using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.SemanticKernel;

namespace SmartShopAi;

public class ShopPlugin(AppDbContext db)
{
	[KernelFunction("check_product_stock")]
	[Description("Searches products in the store catalog by name and returns price and stock quantity.")]
	public async Task<string> CheckProductStockAsync(
		[Description("Product name or keyword to search for")] string productName)
	{
		var products = await db.Products
			.Where(p => p.Name.ToLower().Contains(productName.ToLower()))
			.ToListAsync();

		if (products.Count == 0)
			return $"Product '{productName}' not found.";

		return string.Join("\n", products.Select(p =>
			$"- {p.Name}: price {p.Price} UAH, in stock: {p.StockQuantity} pcs."));
	}

	[KernelFunction("get_order_status")]
	[Description("Checks the current status of a customer order by its numeric ID.")]
	public async Task<string> GetOrderStatusAsync(
		[Description("Numeric order ID, for example 101")] int orderId)
	{
		var order = await db.Orders.FindAsync(orderId);

		if (order is null)
			return $"Order #{orderId} not found.";

		return $"Order #{order.Id} for {order.CustomerName} (total {order.TotalAmount} UAH). Status: {order.Status}.";
	}

	[KernelFunction("create_order")]
	[Description("Creates a new customer order in the database, checks available stock, and reduces the product stock quantity.")]
	public async Task<string> CreateOrderAsync(
	[Description("Customer's name, e.g. Ivan or Maria")] string customerName,
	[Description("Exact or partial product name to order, e.g. Lenovo or Logitech")] string productName,
	[Description("Quantity of items to order (must be 1 or more)")] int quantity)
	{
		if (quantity <= 0)
			return "Error: Quantity must be at least 1.";

		// 1. Ищем товар в базе
		var product = await db.Products
			.FirstOrDefaultAsync(p => p.Name.ToLower().Contains(productName.ToLower()));

		if (product is null)
			return $"Order failed: Product '{productName}' not found in the catalog.";

		// 2. Проверяем, хватает ли товара на складе
		if (product.StockQuantity < quantity)
			return $"Order failed: Not enough stock for '{product.Name}'. Available: {product.StockQuantity} pcs.";

		// 3. Списываем остаток со склада
		product.StockQuantity -= quantity;

		// 4. Создаем новый заказ
		var newOrder = new Order
		{
			CustomerName = customerName,
			Status = "Новый (ожидает подтверждения)",
			TotalAmount = product.Price * quantity
		};

		db.Orders.Add(newOrder);

		// 5. Сохраняем оба изменения (и остаток товара, и новый заказ) в одной транзакции MySQL!
		await db.SaveChangesAsync();

		return $"Order #{newOrder.Id} successfully created for {customerName}! " +
			   $"Product: {product.Name} x{quantity}. Total: {newOrder.TotalAmount} UAH. " +
			   $"Remaining stock: {product.StockQuantity} pcs.";
	}

}
