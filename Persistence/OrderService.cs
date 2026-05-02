using Microsoft.EntityFrameworkCore;
using OrderFlow.Console.Models;

namespace OrderFlow.Console.Persistence;

public static class OrderService
{
    public static async Task ProcessOrderAsync(OrderFlowContext db, int orderId)
    {
        System.Console.WriteLine($"\n[ProcessOrder] Start procesowania zamowienia #{orderId}");

        using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var order = await db.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == orderId)
                ?? throw new InvalidOperationException($"Zamowienie #{orderId} nie istnieje.");

            if (order.Status != OrderStatus.New)
                throw new InvalidOperationException(
                    $"Zamowienie #{orderId} ma status {order.Status} — oczekiwano New.");

            order.Status = OrderStatus.Processing;
            await db.SaveChangesAsync();
            System.Console.WriteLine($"[ProcessOrder] #{orderId}: New → Processing");

            foreach (var item in order.Items)
            {
                var product = await db.Products.FindAsync(item.ProductId)
                    ?? throw new InvalidOperationException($"Produkt #{item.ProductId} nie istnieje.");

                if (product.Stock < item.Quantity)
                    throw new InvalidOperationException(
                        $"Brak towaru: {product.Name} (potrzeba {item.Quantity}, dostepne {product.Stock})");

                product.Stock -= item.Quantity;
                System.Console.WriteLine($"[ProcessOrder] {product.Name}: stock {product.Stock + item.Quantity} → {product.Stock}");
            }
            await db.SaveChangesAsync();

            order.Status = OrderStatus.Completed;
            order.Notes = $"Przetworzone: {DateTime.Now:yyyy-MM-dd HH:mm}";
            await db.SaveChangesAsync();
            System.Console.WriteLine($"[ProcessOrder] #{orderId}: Processing → Completed ✓");

            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            System.Console.WriteLine($"[ProcessOrder] ROLLBACK — {ex.Message}");
            throw;
        }
    }
}
