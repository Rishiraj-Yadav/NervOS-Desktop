using NervOS.Core.Agents;

namespace NervOS.Application.Ports;

public interface ITemplateStore
{
    IReadOnlyList<AgentPackage> Templates();
    void AddTemplate(AgentPackage package);
    void RemoveTemplate(AgentPackage package);
}
