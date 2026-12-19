using NervOS.Application.Ports;
using NervOS.Core.Settings;

namespace NervOS.Application.Settings;

public sealed class Appearance(IPreferences preferences)
{
    public Task<Theme> LoadAsync() => Task.Run(preferences.Open);

    public Task SaveAsync(Theme theme)
    {
        if (!Enum.IsDefined(theme))
            throw new ArgumentOutOfRangeException(nameof(theme));

        return Task.Run(() => preferences.Save(theme));
    }
}
