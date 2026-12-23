namespace NervOS.Application.Ports;

public sealed record ResourcesSample(int? Cpu, int? Ram, int? Gpu, bool? OnBattery);

public interface IResourceMonitor : IDisposable
{
    ResourcesSample Sample();
}
