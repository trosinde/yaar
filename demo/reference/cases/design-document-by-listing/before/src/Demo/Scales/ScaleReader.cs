namespace Demo.Scales;

public sealed class ScaleReader(IScalePort port)
{
    public async Task<decimal> ReadAsync(CancellationToken cancellationToken) =>
        decimal.Parse(await port.AskAsync("WEIGHT", cancellationToken), CultureInfo.InvariantCulture);
}
