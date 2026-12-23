using NervOS.Core.Agents;

namespace NervOS.Application.Ports;

public interface IPackageFiles
{
    AgentPackage ReadPackage(string path);
    void WritePackage(string path, AgentPackage package);
}
