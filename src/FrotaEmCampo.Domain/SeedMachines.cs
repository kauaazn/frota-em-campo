using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Enums;

namespace FrotaEmCampo.Domain;

/// <summary>
/// Fixed fleet used by both the database seed (migration) and the Simulator, so the two
/// always agree on which machine ids exist without any runtime coordination between them.
/// </summary>
public static class SeedMachines
{
    public static readonly IReadOnlyList<Machine> All = new[]
    {
        Machine.Create(Guid.Parse("11111111-0000-0000-0000-000000000001"), "Caminhão Fora-de-Estrada 01", MachineType.Truck),
        Machine.Create(Guid.Parse("11111111-0000-0000-0000-000000000002"), "Caminhão Fora-de-Estrada 02", MachineType.Truck),
        Machine.Create(Guid.Parse("22222222-0000-0000-0000-000000000001"), "Escavadeira Hidráulica 01", MachineType.Excavator),
        Machine.Create(Guid.Parse("22222222-0000-0000-0000-000000000002"), "Escavadeira Hidráulica 02", MachineType.Excavator),
        Machine.Create(Guid.Parse("33333333-0000-0000-0000-000000000001"), "Pá Carregadeira 01", MachineType.Loader)
    };
}
