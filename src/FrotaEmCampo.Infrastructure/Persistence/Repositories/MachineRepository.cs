using FrotaEmCampo.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FrotaEmCampo.Infrastructure.Persistence.Repositories;

public class MachineRepository : IMachineRepository
{
    private readonly FrotaDbContext _dbContext;

    public MachineRepository(FrotaDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Machine>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.Machines
            .AsNoTracking()
            .OrderBy(m => m.Name)
            .ToListAsync(cancellationToken);

    public Task<Machine?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.Machines
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
}
