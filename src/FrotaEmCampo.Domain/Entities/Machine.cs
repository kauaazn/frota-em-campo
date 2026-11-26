using FrotaEmCampo.Domain.Enums;

namespace FrotaEmCampo.Domain.Entities;

public class Machine
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public MachineType Type { get; set; }

    public static Machine Create(Guid id, string name, MachineType type) => new()
    {
        Id = id,
        Name = name,
        Type = type
    };
}
