using System.Text.Json;
using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Infrastructure.Options;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace FrotaEmCampo.Infrastructure.Caching;

public class RedisMachineStateCache : IMachineStateCache
{
    // Stores both timestamp (Unix ms, exact in Lua 5.1 IEEE 754 53-bit double) and JSON payload
    // inside a SINGLE Redis Hash key so compare-and-set is atomic and Redis Cluster safe (no CROSSSLOT).
    private const string CompareAndSetScript = """
        local existing = redis.call('HGET', KEYS[1], 'ts')
        if (existing == false) or (tonumber(ARGV[2]) > tonumber(existing)) then
            redis.call('HSET', KEYS[1], 'state', ARGV[1], 'ts', ARGV[2])
            return 1
        end
        return 0
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly RedisOptions _options;

    public RedisMachineStateCache(IConnectionMultiplexer redis, IOptions<RedisOptions> options)
    {
        _redis = redis;
        _options = options.Value;
    }

    public async Task<MachineLastState?> GetAsync(Guid machineId, CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var value = await db.HashGetAsync(StateKey(machineId), "state");
        return value.IsNullOrEmpty ? null : JsonSerializer.Deserialize<MachineLastState>((string)value!);
    }

    public async Task<IReadOnlyDictionary<Guid, MachineLastState>> GetAllAsync(
        IEnumerable<Guid> machineIds,
        CancellationToken cancellationToken = default)
    {
        var ids = machineIds.ToList();
        if (ids.Count == 0)
            return new Dictionary<Guid, MachineLastState>();

        var db = _redis.GetDatabase();
        var batch = db.CreateBatch();
        var tasks = ids.Select(id => batch.HashGetAsync(StateKey(id), "state")).ToArray();
        batch.Execute();
        var values = await Task.WhenAll(tasks);

        var result = new Dictionary<Guid, MachineLastState>();
        for (var i = 0; i < ids.Count; i++)
        {
            if (values[i].IsNullOrEmpty)
                continue;

            var state = JsonSerializer.Deserialize<MachineLastState>((string)values[i]!);
            if (state is not null)
                result[ids[i]] = state;
        }

        return result;
    }

    public async Task<bool> SetIfNewerAsync(MachineLastState state, CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var json = JsonSerializer.Serialize(state);
        var utc = DateTime.SpecifyKind(state.CollectedAtUtc.ToUniversalTime(), DateTimeKind.Utc);
        var unixMs = new DateTimeOffset(utc).ToUnixTimeMilliseconds();

        var result = await db.ScriptEvaluateAsync(
            CompareAndSetScript,
            new RedisKey[] { StateKey(state.MachineId) },
            new RedisValue[] { json, unixMs });

        return (long)result == 1;
    }

    private string StateKey(Guid machineId) => $"{_options.KeyPrefix}{machineId}";
}
