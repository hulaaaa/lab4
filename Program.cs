using Microsoft.EntityFrameworkCore;
using OrderFlow.Console.Models;
using OrderFlow.Console.Persistence;
Console.WriteLine("LAB 4 — EF Core / OrderFlow ");

using (var db = new OrderFlowContext())
{
    await db.Database.MigrateAsync();
    await DatabaseSeeder.SeedAsync(db);
}

Console.WriteLine("ZADANIE 2 — CRUD");
Console.WriteLine("--- CREATE: nowe zamowienie ---");
using (var db = new OrderFlowContext())
{
    var newOrder = new Order
    {
        CustomerId = 1,
        OrderDate  = DateTime.Now,
        Status     = OrderStatus.New,
        Notes      = "Zamowienie testowe CRUD",
        Items = new List<OrderItem>
        {
            new() { ProductId = 2, Quantity = 3, UnitPrice = 80m   },
            new() { ProductId = 5, Quantity = 5, UnitPrice = 15m   }
        }
    };
    db.Orders.Add(newOrder);
    await db.SaveChangesAsync();
    Console.WriteLine($"Dodano zamowienie #{newOrder.Id} z {newOrder.Items.Count} pozycjami.");
}

Console.WriteLine("\n--- READ: zamowienia z Include ---");
using (var db = new OrderFlowContext())
{
    var orders = await db.Orders
        .Include(o => o.Customer)
        .Include(o => o.Items)
            .ThenInclude(i => i.Product)
        .ToListAsync();

    foreach (var o in orders)
    {
        var total = o.Items.Sum(i => i.Quantity * i.UnitPrice);
        Console.WriteLine($"  #{o.Id} | {o.Customer.Name,-10} | {o.Status,-12} | {total,10:F2} zl");
        foreach (var item in o.Items)
            Console.WriteLine($"       - {item.Product.Name} x{item.Quantity} @ {item.UnitPrice:F2} zl");
    }
}

Console.WriteLine("\n--- UPDATE: zmiana statusu zamowienia #2 ---");
using (var db = new OrderFlowContext())
{
    var order = await db.Orders.FindAsync(2);
    if (order != null)
    {
        var old = order.Status;
        order.Status = OrderStatus.Processing;
        order.Notes  = "Zaktualizowano przez CRUD";
        await db.SaveChangesAsync();
        Console.WriteLine($"Zamowienie #2: {old} → {order.Status}, Notes: '{order.Notes}'");
    }
}

Console.WriteLine("\n--- DELETE: usuniecie zamowienia Cancelled ---");
using (var db = new OrderFlowContext())
{
    var cancelled = await db.Orders
        .FirstOrDefaultAsync(o => o.Status == OrderStatus.Cancelled);

    if (cancelled != null)
    {
        db.Orders.Remove(cancelled);
        await db.SaveChangesAsync();
        Console.WriteLine($"Usunieto zamowienie #{cancelled.Id} (Cancelled).");
    }
}

Console.WriteLine("\n--- DELETE: proba usuniecia klienta z zamowieniami (Restrict) ---");
using (var db = new OrderFlowContext())
{
    var customer = await db.Customers
        .Include(c => c.Orders)
        .FirstOrDefaultAsync(c => c.Orders.Any());

    if (customer != null)
    {
        try
        {
            db.Customers.Remove(customer);
            await db.SaveChangesAsync();
            Console.WriteLine("BLAD — powinien rzucic wyjatek!");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"OK — wyjatek Restrict: {ex.InnerException?.Message ?? ex.Message}");
        }
    }
}


Console.WriteLine("ZADANIE 3 — Zapytania LINQ");

Console.WriteLine("\n--- 1 Zamowienia klientow VIP > 500 zl ---");
using (var db = new OrderFlowContext())
{
    decimal prog = 500m;
    var vipOrders = await db.Orders
        .Include(o => o.Customer)
        .Include(o => o.Items)
        .Where(o => o.Customer.IsVip)
        .ToListAsync();

    var filtered = vipOrders
        .Where(o => o.Items.Sum(i => i.Quantity * i.UnitPrice) > prog)
        .Select(o => new
        {
            o.Id,
            Klient = o.Customer.Name,
            Kwota  = o.Items.Sum(i => i.Quantity * i.UnitPrice)
        })
        .OrderByDescending(x => x.Kwota)
        .ToList();

    foreach (var x in filtered)
        Console.WriteLine($"  #{x.Id} | {x.Klient,-10} | {x.Kwota,10:F2} zl");
}

Console.WriteLine("\n--- 1 Ranking klientow wg wartosci zamowien ---");
using (var db = new OrderFlowContext())
{
    var ranking = await db.Customers
        .Select(c => new
        {
            Klient  = c.Name,
            Wartosc = c.Orders
                .SelectMany(o => o.Items)
                .Sum(i => (decimal?)(i.Quantity * i.UnitPrice)) ?? 0m
        })
        .OrderByDescending(x => x.Wartosc)
        .ToListAsync();

    int pos = 1;
    foreach (var x in ranking)
        Console.WriteLine($"  {pos++}. {x.Klient,-10} | {x.Wartosc,10:F2} zl");
}

Console.WriteLine("\n--- 3 Srednia wartosc zamowienia per miasto ---");
using (var db = new OrderFlowContext())
{
    var cities = await db.Orders
        .Include(o => o.Customer)
        .Include(o => o.Items)
        .ToListAsync();

    var byCities = cities
        .GroupBy(o => o.Customer.City)
        .Select(g => new
        {
            Miasto  = g.Key,
            Srednia = g.Average(o => o.Items.Sum(i => i.Quantity * i.UnitPrice))
        })
        .OrderByDescending(x => x.Srednia)
        .ToList();

    foreach (var x in byCities)
        Console.WriteLine($"  {x.Miasto,-12} | srednia: {x.Srednia,10:F2} zl");
}

Console.WriteLine("\n--- 4 Produkty nigdy nie zamowione ---");
using (var db = new OrderFlowContext())
{
    var neverOrdered = await db.Products
        .Where(p => !p.OrderItems.Any())
        .Select(p => new { p.Id, p.Name, p.Category })
        .ToListAsync();

    if (!neverOrdered.Any())
        Console.WriteLine("  Wszystkie produkty zostaly zamowione.");
    else
        foreach (var p in neverOrdered)
            Console.WriteLine($"  #{p.Id} {p.Name} ({p.Category})");
}

Console.WriteLine("\n--- 5 Dynamiczne zapytanie (filtr statusu + min kwota) ---");
using (var db = new OrderFlowContext())
{
    OrderStatus? statusFilter = OrderStatus.New;
    decimal minAmount = 200m;

    Console.WriteLine($"  Filtry: status={statusFilter}, minKwota={minAmount} zl");

    IQueryable<Order> query = db.Orders
        .Include(o => o.Customer)
        .Include(o => o.Items);

    if (statusFilter.HasValue)
        query = query.Where(o => o.Status == statusFilter.Value);

    var list = await query.ToListAsync();
    var results = list
        .Where(o => o.Items.Sum(i => i.Quantity * i.UnitPrice) >= minAmount)
        .ToList();

    foreach (var o in results)
    {
        var total = o.Items.Sum(i => i.Quantity * i.UnitPrice);
        Console.WriteLine($"  #{o.Id} | {o.Customer.Name,-10} | {o.Status,-12} | {total,10:F2} zl");
    }
}

Console.WriteLine(" ZADANIE 3 — Transakcje");

Console.WriteLine("\n--- Scenariusz SUKCESU (zamowienie 5) ---");
using (var db = new OrderFlowContext())
{
    try
    {
        await OrderService.ProcessOrderAsync(db, 5);
        Console.WriteLine("Transakcja zakonczona sukcesem ✓");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Blad: {ex.Message}");
    }
}

Console.WriteLine("\n--- Scenariusz PORAZKI (niski stock) ---");
using (var db = new OrderFlowContext())
{
    var product = await db.Products.FindAsync(3);
    if (product != null)
    {
        product.Stock = 1;
        await db.SaveChangesAsync();
        Console.WriteLine($"[Test] Ustawiono stock produktu #{product.Id} na {product.Stock}");
    }
}

using (var db = new OrderFlowContext())
{
    var ord6 = await db.Orders.FindAsync(6);
    if (ord6 != null && ord6.Status != OrderStatus.New)
    {
        ord6.Status = OrderStatus.New;
        await db.SaveChangesAsync();
    }

    try
    {
        await OrderService.ProcessOrderAsync(db, 6);
        Console.WriteLine("BLAD — powinno rzucic wyjatek!");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"OK — Rollback wykonany: {ex.Message}");
    }
}

using (var db = new OrderFlowContext())
{
    var ord = await db.Orders.FindAsync(6);
    Console.WriteLine($"\n Status zamowienia 6 po rollback: {ord?.Status} (oczekiwano New)");
}

Console.WriteLine(" LAB 4 — Koniec");
