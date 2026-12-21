namespace Demo.Orders;

public sealed class OrderFile(string path)
{
    public IReadOnlyList<Order> Load()
    {
        try
        {
            return OrderJson.Parse(File.ReadAllText(path));
        }
        catch (IOException ex)
        {
            throw new OrdersUnavailableException(path, ex);
        }
    }
}
