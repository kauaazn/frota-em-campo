using System.Text.Json;
using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Infrastructure.Options;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace FrotaEmCampo.Infrastructure.Caching;

public class RedisMachineStateCache : IMachineStateCache
{
    // Compares the new reading's timestamp (ticks) against the stored one and only writes
    // when it is newer, atomically, so two consumers racing on the same key can't corrupt it.
    private const string CompareAndSetScript = """
        local existing = redis.call('GET', KEYS[2])
        if (existing == false) or (tonumber(ARGV[2]) > tonumber(existing)) then
            redis.call('SET', KEYS[1], ARGV[1])
            redis.call('SET', KEYS[2], ARGV[2])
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
        var value = await db.StringGetAsync(StateKey(machineId));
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
        var keys = ids.Select(id => (RedisKey)StateKey(id)).ToArray();
        var values = await db.StringGetAsync(keys);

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
        var ticks = state.CollectedAtUtc.Ticks;

        var result = await db.ScriptEvaluateAsync(
            CompareAndSetScript,
            new RedisKey[] { StateKey(state.MachineId), TimestampKey(state.MachineId) },
            new RedisValue[] { json, ticks });

        return (long)result == 1;
    }

    private string StateKey(Guid machineId) => $"{_options.KeyPrefix}{machineId}";

    private string TimestampKey(Guid machineId) => $"{StateKey(machineId)}:ts";
}
