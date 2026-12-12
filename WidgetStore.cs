using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PhoneRemote;

internal record WidgetGrant(string Id, string Name, string Action, string Hash);
internal record WidgetRequest(string? Key);

internal sealed class WidgetStore
{
    private readonly object sync = new();
    private readonly string file;
    private WidgetGrant[] entries = [];
    private readonly Dictionary<string,long> last = new();

    internal WidgetStore(string folder)
    {
        file = Path.Combine(folder, "widgets.json");
        if (!File.Exists(file)) return;
        try
        {
            entries = (JsonSerializer.Deserialize<WidgetGrant[]>(File.ReadAllText(file)) ?? [])
                .Where(x => x is { Hash.Length: 64 } && Guid.TryParseExact(x.Id,"N",out _) &&
                    (x.Action == "display-off" || Guid.TryParseExact(x.Action,"N",out _))).Take(16).ToArray();
        }
        catch (JsonException) { }
    }

    internal WidgetGrant[] Items { get { lock(sync) return entries.ToArray(); } }

    private void Save(WidgetGrant[] next)
    {
        File.WriteAllText(file + ".new", JsonSerializer.Serialize(next));
        File.Move(file + ".new", file, true);
        entries = next;
    }

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    internal string Create(string name, string action)
    {
        if (action != "display-off" && !Guid.TryParseExact(action,"N",out _)) throw new ArgumentException();
        lock(sync)
        {
            if (entries.Length >= 16) throw new InvalidOperationException("Удали лишний ключ. Можно сохранить до 16 виджетов.");
            var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            Save([..entries, new(Guid.NewGuid().ToString("N"), name, action, Hash(key))]);
            return key;
        }
    }

    internal void Revoke(string id)
    {
        lock(sync)
        {
            Save(entries.Where(x => x.Id != id).ToArray());
            last.Remove(id);
        }
    }

    internal bool Active(string owner)
    {
        lock(sync) return entries.Any(x => owner == "widget-" + x.Id);
    }

    internal WidgetGrant? Authorize(string? key, out bool busy)
    {
        busy = false;
        if (key is not {Length:64}) return null;
        var hash = Encoding.ASCII.GetBytes(Hash(key));
        lock(sync)
        {
            var grant = entries.FirstOrDefault(x => CryptographicOperations.FixedTimeEquals(hash, Encoding.ASCII.GetBytes(x.Hash)));
            if (grant == null) return null;
            var now = Environment.TickCount64;
            if (last.TryGetValue(grant.Id, out var previous) && now - previous < 2000)
            { busy = true; return null; }
            last[grant.Id] = now;
            return grant;
        }
    }
}
