using System.IO.Compression;
using UglyToad.PdfPig.Filters;
using UglyToad.PdfPig.Tokens;

namespace NervOS.Infrastructure.Documents;

// Limit stream expansion independently of the PDF's declared sizes.
internal sealed class LimitedFilters : IFilterProvider
{
    private readonly IFilterProvider defaults = DefaultFilterProvider.Instance;
    private int remaining = 32 * 1024 * 1024;

    public IReadOnlyList<IFilter> GetFilters(DictionaryToken token) => Wrap(defaults.GetFilters(token));
    public IReadOnlyList<IFilter> GetNamedFilters(IReadOnlyList<NameToken> names) => Wrap(defaults.GetNamedFilters(names));
    public IReadOnlyList<IFilter> GetAllFilters() => Wrap(defaults.GetAllFilters());

    private IFilter[] Wrap(IReadOnlyList<IFilter> filters) =>
        filters.Select(f => (IFilter)new LimitedFilter(this, f)).ToArray();

    private sealed class LimitedFilter(LimitedFilters budget, IFilter inner) : IFilter
    {
        public bool IsSupported => inner.IsSupported;
        public Memory<byte> Decode(Memory<byte> input, DictionaryToken dictionary, IFilterProvider provider, int index)
        {
            // Preflight compressed data without allocating the expanded stream.
            if (inner is FlateFilter)
            {
                using var source = new MemoryStream(input.ToArray());
                using var inflater = new ZLibStream(source, CompressionMode.Decompress);
                Span<byte> block = stackalloc byte[8192];
                int size = 0, count;
                while ((count = inflater.Read(block)) > 0)
                    if ((size += count) > budget.remaining) throw new InvalidDataException();
            }
            else if (inner is not (Ascii85Filter or AsciiHexDecodeFilter))
                throw new InvalidDataException();

            var data = inner.Decode(input, dictionary, provider, index);
            if ((budget.remaining -= data.Length) < 0) throw new InvalidDataException();
            return data;
        }
    }
}
