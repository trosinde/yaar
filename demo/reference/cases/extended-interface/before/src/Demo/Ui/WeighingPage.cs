namespace Demo.Ui;

public sealed class WeighingPage(IDeviceService device)
{
    public Task<Weight> OnWeighAsync(CancellationToken token) => device.WeighAsync(token);
}
