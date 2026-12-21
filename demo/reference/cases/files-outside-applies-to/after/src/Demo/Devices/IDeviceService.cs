namespace Demo.Devices;

public interface IDeviceService
{
    Task<Weight> WeighAsync(CancellationToken token);

    Task TareAsync(CancellationToken token);

    Task CalibrateAsync(CalibrationPlan plan, CancellationToken token);

    Task UpdateFirmwareAsync(Stream image, CancellationToken token);

    string SerialNumber { get; }

    string FirmwareVersion { get; }

    Task SendReportAsync(string mailAddress, CancellationToken token);
}
