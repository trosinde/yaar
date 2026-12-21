namespace Demo.Devices;

public sealed class DeviceService(IDevicePort port) : IScale, IReportSender
{
    private Weight _last = Weight.Zero;

    public Weight Last => _last;

    public async Task<Weight> WeighAsync(CancellationToken token)
    {
        _last = await port.ReadWeightAsync(token);
        return _last;
    }

    public Task TareAsync(CancellationToken token) => port.SendAsync("T", token);
}
