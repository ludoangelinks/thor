namespace MremoteLP.Core.Model;

public class TunnelDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public TunnelKind Kind { get; set; }
    public string BindAddress { get; set; } = "127.0.0.1";
    public int BindPort { get; set; }
    public string? DestinationHost { get; set; }
    public int? DestinationPort { get; set; }
    public bool AutoStart { get; set; } = true;
    public string? Description { get; set; }
}
