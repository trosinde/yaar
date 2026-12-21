namespace Demo.Orders;

public sealed class OrderRelease(IOrderStore store, ICreditCheck credit, IAuditLog audit)
{
    public async Task ReleaseAsync(OrderId id, CancellationToken token)
    {
        var order = await store.GetAsync(id, token);
        await credit.EnsureCoveredAsync(order, token);
        await store.SaveAsync(order with { State = OrderState.Released }, token);
        await audit.WriteAsync("released", id, token);
    }
}
