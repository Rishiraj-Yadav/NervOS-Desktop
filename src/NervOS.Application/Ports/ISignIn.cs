namespace NervOS.Application.Ports;

public interface ISignIn
{
    bool Enabled { get; }
    bool TrySet(bool enabled);
}
