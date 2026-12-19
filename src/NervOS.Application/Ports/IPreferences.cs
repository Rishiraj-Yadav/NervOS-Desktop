using NervOS.Core.Settings;

namespace NervOS.Application.Ports;

public interface IPreferences
{
    Theme Open();
    void Save(Theme theme);
}

public sealed class PreferencesUnavailableException : Exception;
