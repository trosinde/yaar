namespace Demo.Orders;

public interface IOrderStore
{
    Task SaveAsync(Order order, CancellationToken token);
}
