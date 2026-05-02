using Microsoft.EntityFrameworkCore;
using OrderFlow.Console.Models;

namespace OrderFlow.Console.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(OrderFlowContext db)
    {
        if (await db.Customers.AnyAsync())
        {
            System.Console.WriteLine("[Seeder] Baza zawiera juz dane — pomijam seedowanie.");
            return;
        }

        System.Console.WriteLine("[Seeder] Seedowanie bazy danych...");

        var products = new List<Product>
        {
            new() { Id = 1, Name = "Towar1", Category = "Elektronika", Price = 3500m, Stock = 10 },
            new() { Id = 2, Name = "Towar2", Category = "Elektronika", Price = 80m,   Stock = 50 },
            new() { Id = 3, Name = "Towar3", Category = "Elektronika", Price = 1200m, Stock = 15 },
            new() { Id = 4, Name = "Towar4", Category = "Meble",       Price = 900m,  Stock = 20 },
            new() { Id = 5, Name = "Towar5", Category = "Meble",       Price = 15m,   Stock = 200 },
            new() { Id = 6, Name = "Towar6", Category = "Meble",       Price = 5m,    Stock = 500 },
        };
        db.Products.AddRange(products);
        await db.SaveChangesAsync();

        var customers = new List<Customer>
        {
            new() { Id = 1, Name = "Dmytro", City = "Krakow",   IsVip = true,  Email = "dmytro@example.com" },
            new() { Id = 2, Name = "Alina",  City = "Krakow",   IsVip = true,  Email = "alina@example.com"  },
            new() { Id = 3, Name = "Maria",  City = "Warszawa", IsVip = false, Email = null                  },
            new() { Id = 4, Name = "Wasyl",  City = "Lwow",     IsVip = false, Email = "wasyl@example.com"  },
        };
        db.Customers.AddRange(customers);
        await db.SaveChangesAsync();

        var orders = new List<Order>
        {
            new()
            {
                Id = 1, CustomerId = 1, OrderDate = new DateTime(2025, 3, 10),
                Status = OrderStatus.Completed, Notes = "Priorytetowe",
                Items = new List<OrderItem>
                {
                    new() { ProductId = 1, Quantity = 1, UnitPrice = 3500m },
                    new() { ProductId = 2, Quantity = 2, UnitPrice = 80m   }
                }
            },
            new()
            {
                Id = 2, CustomerId = 2, OrderDate = new DateTime(2025, 3, 12),
                Status = OrderStatus.New,
                Items = new List<OrderItem>
                {
                    new() { ProductId = 3, Quantity = 1, UnitPrice = 1200m },
                    new() { ProductId = 4, Quantity = 1, UnitPrice = 900m  }
                }
            },
            new()
            {
                Id = 3, CustomerId = 1, OrderDate = new DateTime(2025, 3, 15),
                Status = OrderStatus.Processing,
                Items = new List<OrderItem>
                {
                    new() { ProductId = 5, Quantity = 10, UnitPrice = 15m },
                    new() { ProductId = 6, Quantity = 20, UnitPrice = 5m  }
                }
            },
            new()
            {
                Id = 4, CustomerId = 3, OrderDate = new DateTime(2025, 3, 18),
                Status = OrderStatus.Cancelled,
                Items = new List<OrderItem>
                {
                    new() { ProductId = 1, Quantity = 2, UnitPrice = 3500m }
                }
            },
            new()
            {
                Id = 5, CustomerId = 4, OrderDate = new DateTime(2025, 3, 20),
                Status = OrderStatus.New,
                Items = new List<OrderItem>
                {
                    new() { ProductId = 2, Quantity = 5, UnitPrice = 80m  },
                    new() { ProductId = 4, Quantity = 1, UnitPrice = 900m }
                }
            },
            new()
            {
                Id = 6, CustomerId = 2, OrderDate = new DateTime(2025, 4, 1),
                Status = OrderStatus.New,
                Items = new List<OrderItem>
                {
                    new() { ProductId = 3, Quantity = 2, UnitPrice = 1200m }
                }
            },
        };
        db.Orders.AddRange(orders);
        await db.SaveChangesAsync();

        System.Console.WriteLine("[Seeder] Seedowanie zakonczone — " +
            $"{products.Count} produktow, {customers.Count} klientow, {orders.Count} zamowien.");
    }
}
