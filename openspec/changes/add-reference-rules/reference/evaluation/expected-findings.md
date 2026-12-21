# Expected findings of the reference set

Synthetic only. `- before:` holds a file as it was before the change (change add-reference-rules, D2): with the same path as `- file:` a
changed file, alone an unchanged file that does not stand in the diff but can be read.

## DESIGN-001

### bad: new interface mixes four concerns
- expect: finding
- file: src/Demo/Devices/IDeviceService.cs

```csharp
namespace Demo.Devices;

public interface IDeviceService
{
    Task<Weight> WeighAsync(CancellationToken token);

    Task TareAsync(CancellationToken token);

    Task UpdateFirmwareAsync(Stream image, CancellationToken token);

    IReadOnlyList<LogEntry> ReadLog();

    void ClearLog();

    Task SendReportAsync(string mailAddress, CancellationToken token);
}
```

### good: two small interfaces
- expect: clean
- file: src/Demo/Devices/IScale.cs

```csharp
namespace Demo.Devices;

public interface IScale
{
    Task<Weight> WeighAsync(CancellationToken token);

    Task TareAsync(CancellationToken token);
}
```

- file: src/Demo/Reports/IReportSender.cs

```csharp
namespace Demo.Reports;

public interface IReportSender
{
    Task SendAsync(Report report, CancellationToken token);
}
```

### good: members that need each other
- expect: clean
- file: src/Demo/Devices/IDeviceConnection.cs

```csharp
namespace Demo.Devices;

public interface IDeviceConnection
{
    Task OpenAsync(CancellationToken token);

    Task<string> ReadLineAsync(CancellationToken token);

    Task WriteLineAsync(string text, CancellationToken token);

    Task CloseAsync();
}
```

### good: mirrors a device protocol
- expect: clean
- file: src/Demo/Devices/IBalanceProtocol.cs

```csharp
namespace Demo.Devices;

/// <summary>One method per command of the balance protocol, named like the command.</summary>
public interface IBalanceProtocol
{
    Task<string> SendWeightAsync(CancellationToken token);

    Task<string> ZeroAsync(CancellationToken token);

    Task<string> ReadSerialNumberAsync(CancellationToken token);

    Task<string> ResetAsync(CancellationToken token);
}
```

### bad: foreign member added to an existing interface
- expect: finding
- line: 17
- before: src/Demo/Devices/IDeviceService.cs

```csharp
namespace Demo.Devices;

public interface IDeviceService
{
    Task<Weight> WeighAsync(CancellationToken token);

    Task TareAsync(CancellationToken token);

    Task CalibrateAsync(CalibrationPlan plan, CancellationToken token);

    Task UpdateFirmwareAsync(Stream image, CancellationToken token);

    string SerialNumber { get; }

    string FirmwareVersion { get; }
}
```

- file: src/Demo/Devices/IDeviceService.cs

```csharp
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
```

### good: fitting member added to an existing interface
- expect: clean
- before: src/Demo/Devices/IDeviceService.cs

```csharp
namespace Demo.Devices;

public interface IDeviceService
{
    Task<Weight> WeighAsync(CancellationToken token);

    Task TareAsync(CancellationToken token);

    Task CalibrateAsync(CalibrationPlan plan, CancellationToken token);

    Task UpdateFirmwareAsync(Stream image, CancellationToken token);

    string SerialNumber { get; }

    string FirmwareVersion { get; }
}
```

- file: src/Demo/Devices/IDeviceService.cs

```csharp
namespace Demo.Devices;

public interface IDeviceService
{
    Task<Weight> WeighAsync(CancellationToken token);

    Task TareAsync(CancellationToken token);

    Task CalibrateAsync(CalibrationPlan plan, CancellationToken token);

    Task UpdateFirmwareAsync(Stream image, CancellationToken token);

    string SerialNumber { get; }

    string FirmwareVersion { get; }

    Task ZeroAsync(CancellationToken token);
}
```

## DESIGN-002

### bad: database type as return value
- expect: finding
- line: 5
- file: src/Demo/Orders/IOrderStore.cs

```csharp
namespace Demo.Orders;

public interface IOrderStore
{
    Task<SqlDataReader> LoadOpenAsync(CancellationToken token);
}
```

### good: domain type as return value
- expect: clean
- file: src/Demo/Orders/IOrderStore.cs

```csharp
namespace Demo.Orders;

public interface IOrderStore
{
    Task<IReadOnlyList<Order>> LoadOpenAsync(CancellationToken token);
}
```

### good: the technology is the purpose
- expect: clean
- file: src/Demo/Data/IDbConnectionFactory.cs

```csharp
namespace Demo.Data;

public interface IDbConnectionFactory
{
    Task<DbConnection> OpenAsync(CancellationToken token);
}
```

## DESIGN-003

### bad: new class weighs and sends mail
- expect: finding
- line: 3
- file: src/Demo/Devices/DeviceService.cs

```csharp
namespace Demo.Devices;

public sealed class DeviceService(IDevicePort port) : IScale, IReportSender
{
    public Task<Weight> WeighAsync(CancellationToken token) => port.ReadWeightAsync(token);

    public Task TareAsync(CancellationToken token) => port.SendAsync("T", token);

    public async Task SendAsync(Report report, CancellationToken token)
    {
        using var client = new SmtpClient();
        await client.SendMailAsync(report.ToMail(), token);
    }
}
```

### bad: class gets an interface of another task
- expect: finding
- line: 3
- before: src/Demo/Devices/DeviceService.cs

```csharp
namespace Demo.Devices;

public sealed class DeviceService(IDevicePort port) : IScale
{
    public Task<Weight> WeighAsync(CancellationToken token) => port.ReadWeightAsync(token);

    public Task TareAsync(CancellationToken token) => port.SendAsync("T", token);
}
```

- file: src/Demo/Devices/DeviceService.cs

```csharp
namespace Demo.Devices;

public sealed class DeviceService(IDevicePort port) : IScale, IReportSender
{
    public Task<Weight> WeighAsync(CancellationToken token) => port.ReadWeightAsync(token);

    public Task TareAsync(CancellationToken token) => port.SendAsync("T", token);

    public async Task SendAsync(Report report, CancellationToken token)
    {
        using var client = new SmtpClient();
        await client.SendMailAsync(report.ToMail(), token);
    }
}
```

### good: three interfaces, one task
- expect: clean
- file: src/Demo/Devices/WeightSeries.cs

```csharp
namespace Demo.Devices;

public sealed class WeightSeries(IReadOnlyList<Weight> weights) : IReadOnlyList<Weight>, IEquatable<WeightSeries>, IFormattable
{
    public int Count => weights.Count;

    public Weight this[int index] => weights[index];

    public IEnumerator<Weight> GetEnumerator() => weights.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(WeightSeries? other) => other is not null && weights.SequenceEqual(other);

    public override bool Equals(object? obj) => Equals(obj as WeightSeries);

    public override int GetHashCode() => weights.Count;

    public string ToString(string? format, IFormatProvider? provider) =>
        string.Join("; ", weights.Select(w => w.ToString(format, provider)));
}
```

## ERROR-001

### bad: unreadable file becomes an empty list
- expect: finding
- line: 13
- file: src/Demo/Orders/OrderFile.cs

```csharp
namespace Demo.Orders;

public sealed class OrderFile(string path)
{
    public IReadOnlyList<Order> Load()
    {
        try
        {
            return OrderJson.Parse(File.ReadAllText(path));
        }
        catch (IOException)
        {
            return [];
        }
    }
}
```

### good: failure reaches the caller
- expect: clean
- file: src/Demo/Orders/OrderFile.cs

```csharp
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
```

### good: no file yet
- expect: clean
- file: src/Demo/Orders/OrderFile.cs

```csharp
namespace Demo.Orders;

public sealed class OrderFile(string path)
{
    public IReadOnlyList<Order> Load()
    {
        // No file: nobody has stored an order yet.
        return File.Exists(path) ? OrderJson.Parse(File.ReadAllText(path)) : [];
    }
}
```

## ARCH-001

### bad: second implementation without the credit check
- expect: finding
- before: src/Demo/Orders/OrderRelease.cs

```csharp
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
```

- file: src/Demo/Import/NightlyImport.cs

```csharp
namespace Demo.Import;

public sealed class NightlyImport(IOrderStore store)
{
    public async Task FinishAsync(OrderId id, CancellationToken token)
    {
        var order = await store.GetAsync(id, token);
        await store.SaveAsync(order with { State = OrderState.Released }, token);
    }
}
```

### good: calls the existing workflow
- expect: clean
- before: src/Demo/Orders/OrderRelease.cs

```csharp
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
```

- file: src/Demo/Import/NightlyImport.cs

```csharp
namespace Demo.Import;

public sealed class NightlyImport(OrderRelease release)
{
    public Task FinishAsync(OrderId id, CancellationToken token) => release.ReleaseAsync(id, token);
}
```
