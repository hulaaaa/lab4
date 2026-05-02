using OrderFlow.Console.Models;

namespace OrderFlow.Console.Services;

public class OrderStatusChangedEventArgs : EventArgs
{
    public Order Order { get; }
    public OrderStatus OldStatus { get; }
    public OrderStatus NewStatus { get; }

    public OrderStatusChangedEventArgs(Order order, OrderStatus oldStatus, OrderStatus newStatus)
    {
        Order = order;
        OldStatus = oldStatus;
        NewStatus = newStatus;
    }
}

public class OrderPipeline
{
    private readonly OrderValidator _validator = new OrderValidator();
    private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(3);

    public event EventHandler<OrderStatusChangedEventArgs>? StatusChanged;

    private void ChangeStatus(Order order, OrderStatus newStatus)
    {
        var old = order.Status;
        order.Status = newStatus;
        StatusChanged?.Invoke(this, new OrderStatusChangedEventArgs(order, old, newStatus));
    }

    public async Task ProcessOrderAsync(Order order)
    {
        await _semaphore.WaitAsync();
        try
        {
            System.Console.WriteLine($"  [Pipeline] Order #{order.Id} — start przetwarzania");

            var errors = _validator.ValidateAll(order);
            if (errors.Count > 0)
            {
                System.Console.WriteLine($"  [Pipeline] Order #{order.Id} — blad walidacji: {string.Join(", ", errors)}");
                ChangeStatus(order, OrderStatus.Cancelled);
                return;
            }
            ChangeStatus(order, OrderStatus.Validated);

            await Task.Delay(200);
            ChangeStatus(order, OrderStatus.Processing);

            await Task.Delay(300);
            ChangeStatus(order, OrderStatus.Completed);

            System.Console.WriteLine($"  [Pipeline] Order #{order.Id} — zakonczone pomyslnie");
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
