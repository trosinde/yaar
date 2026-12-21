namespace Demo.Import;

public sealed class NightlyImport(IOrderStore store)
{
    public async Task FinishAsync(OrderId id, CancellationToken token)
    {
        var order = await store.GetAsync(id, token);
        await store.SaveAsync(order with { State = OrderState.Released }, token);
    }
}
