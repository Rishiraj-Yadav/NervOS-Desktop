using NervOS.Core.Writing;

namespace NervOS.Application.Ports;

public sealed record LocalCatalog(Failure Failure, IReadOnlyList<Destination> Models);

public interface ILocalModels
{
    Task<LocalCatalog> DiscoverAsync(CancellationToken token);
    Task<Reply> GenerateAsync(Review review, CancellationToken token);
}
