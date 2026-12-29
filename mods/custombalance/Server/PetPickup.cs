using System.Runtime.CompilerServices;
using System.Text.Json;
using GameServer.Core.Protocol.Instance;
using GameServer.Modules.CosmeticsAndPets;

/// <summary>
/// Pet Pickup (owner, December 29): the pet a character wears fetches gold, currency (orbs, shards) and scarabs lying
/// near its owner, one stack at a time, and puts them in the owner's inventory. Only what a loot filter would show: the
/// currencies and scarabs of Loot Cleanup's lists (the ones a NeverSink strict filter hides) are left on the ground, and
/// so are items a player dropped. On for every character that wears a pet; <c>/petpickup off</c> turns it off for the
/// character (saved in <see cref="SavePath"/>).
/// </summary>
static class PetPickup
{
    /// <summary>How far from its owner the pet goes for a stack (cells), and how long it may take to reach one.</summary>
    const int Range = 45;
    const double WalkTimeout = 8;
    /// <summary>A stack the pet could not take (no room, blocked) is left alone this long.</summary>
    const double RetryDelay = 3;
    /// <summary>The pet runs faster than its owner, so it keeps up while fetching.</summary>
    const double PetSpeed = 2;

    static readonly string SavePath = Path.Combine("data", "custombalance", "pet-pickup.json");
    static readonly object Gate = new();
    static HashSet<string> off = new(StringComparer.Ordinal);
    static HashSet<string> hiddenCurrencies = new(StringComparer.Ordinal);
    static HashSet<string> hiddenScarabs = new(StringComparer.Ordinal);

    sealed class Run
    {
        internal readonly SemaphoreSlim Busy = new(1, 1);
        internal readonly Dictionary<uint, double> SkipUntil = [];
        internal uint? Target, Pet;
        internal double Clock, TargetSince;
    }

    static readonly ConditionalWeakTable<Player, Run> Runs = new();

    internal static void Register(IModContext mod, IEnumerable<string> junkCurrencies, IEnumerable<string> junkScarabs)
    {
        hiddenCurrencies = new(junkCurrencies, StringComparer.Ordinal);
        hiddenScarabs = new(junkScarabs, StringComparer.Ordinal);
        Load(mod);
        GameEvents.AreaTick.Add(mod.Manifest.Id, GameEvents.Always(Tick));
        GameEvents.MovementSpeed.Add(mod.Manifest.Id, (player, id, speed) =>
        {
            if (!On(player)) return speed;
            lock (player.Pets) return player.Pets.ContainsKey(id) ? speed * PetSpeed : speed;
        });
        GameEvents.Command(mod.Manifest.Id, "petpickup",
            "/petpickup [on|off] (your pet fetches gold, currency and scarabs a loot filter shows)", (player, args) => Command(mod, player, args));
    }

    static string KeyOf(Player player) =>
        player.Character.Id is { } id ? id.ToString("D") : "name:" + (player.Character.Name ?? "");

    static bool On(Player player)
    {
        lock (Gate) return !off.Contains(KeyOf(player));
    }

    /// <summary>Gold, and every stackable currency and scarab that is not in Loot Cleanup's lists.</summary>
    static bool Wanted(WorldItemObject drop, ItemCatalog.BaseType type)
    {
        if (drop.PlayerDropped || type.Quest is not null) return false;
        if (Game.IsGold(drop)) return true;
        if (type.MaxStack <= 1) return false;
        if (type.Id.Contains("Scarab", StringComparison.Ordinal)) return !hiddenScarabs.Contains(type.Name);
        return type.Class == "StackableCurrency" && !hiddenCurrencies.Contains(type.Name);
    }

    static bool CanCollect(Player player) => Game.CurrentGameRules && !player.Closed && !player.LeavingArea && !player.Paused
        && player.Connection.PlayerSent && player.PlayerLife > 0 && Program.ModulesFor(player).Contains("Cosmetics")
        && GameEvents.AllowsLoot(player) && On(player);

    static bool Seen(Player player, uint id)
    {
        var origin = player.Instance.Ground.Origin(id);
        return origin.Shared || ReferenceEquals(origin.By, player);
    }

    static (int X, int Y) Where(Player player, double now) { var at = player.Walk.Position(now); return ((int)at.X, (int)at.Y); }

    static double Distance((int X, int Y) a, (int X, int Y) b) => Math.Sqrt((double)(a.X - b.X) * (a.X - b.X) + (double)(a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>The wanted stack nearest to the pet (or to the owner when the pet is not out yet), within range of the owner.</summary>
    static (uint Id, WorldItemObject Drop)? Next(Player player, Run run)
    {
        double now = player.Clock.Elapsed.TotalSeconds;
        var owner = Where(player, now);
        var from = owner;
        lock (player.Pets)
            if (run.Pet is uint petId && player.Pets.TryGetValue(petId, out var pet)) { var at = pet.Walk.Position(now); from = ((int)at.X, (int)at.Y); }
        var catalog = Game.ItemsFor(player);
        (uint, WorldItemObject)? best = null;
        double bestDistance = double.MaxValue;
        foreach (var (id, drop) in player.Instance.Ground.Within(owner.X, owner.Y, Range, _ => true))
        {
            if (run.SkipUntil.ContainsKey(id) || !Seen(player, id) || catalog.ByHash(drop.Item.TypeHash) is not { } type
                || !Wanted(drop, type)) continue;
            double distance = Distance(from, (drop.GridX, drop.GridY));
            if (distance < bestDistance) { bestDistance = distance; best = (id, drop); }
        }
        return best;
    }

    static async Task Tick(Player player, double seconds)
    {
        var run = Runs.GetValue(player, _ => new());
        if (!await run.Busy.WaitAsync(0)) return;
        try
        {
            run.Clock += Math.Max(0, seconds);
            foreach (var expired in run.SkipUntil.Where(e => e.Value <= run.Clock).Select(e => e.Key).ToArray())
                run.SkipUntil.Remove(expired);
            bool petOut;
            lock (player.Pets) petOut = player.Pets.Count > 0;
            if (!petOut || !CanCollect(player) || Next(player, run) is not { } next)
            {
                await Return(player, run);
                return;
            }
            var (id, drop) = next;
            if (run.Target != id && !await Send(player, run, id, drop)) return;

            Game.GroundPickup? taken = null;
            bool reached = false;
            lock (player.Pets)
            {
                double now = player.Clock.Elapsed.TotalSeconds;
                if (run.Pet is uint petId && player.Pets.TryGetValue(petId, out var pet)
                    && ReferenceEquals(player.Instance.Ground.Get(id), drop) && Seen(player, id))
                {
                    var at = pet.Walk.Position(now);
                    reached = Distance(((int)at.X, (int)at.Y), (drop.GridX, drop.GridY)) <= 2;
                    if (reached) taken = Game.TakeGroundStack(player, id, drop);
                }
            }
            if (!reached && run.Clock - run.TargetSince < WalkTimeout) return;
            run.Target = null;
            if (taken is not null) await Game.SendPickup(player, id, taken);
            else run.SkipUntil[id] = run.Clock + RetryDelay;
            // Straight on to the next stack, so the pet does not walk back to its owner in between.
            if (CanCollect(player) && Next(player, run) is { } after) await Send(player, run, after.Id, after.Drop);
            else await Return(player, run);
        }
        finally { run.Busy.Release(); }
    }

    /// <summary>Sends the pet nearest to the stack (or the one already fetching) to it.</summary>
    static async Task<bool> Send(Player player, Run run, uint id, WorldItemObject drop)
    {
        var to = (drop.GridX, drop.GridY);
        uint petId;
        lock (player.Pets)
        {
            if (player.Pets.Count == 0) { run.Target = run.Pet = null; return false; }
            double now = player.Clock.Elapsed.TotalSeconds;
            petId = run.Pet is uint current && player.Pets.ContainsKey(current) ? current
                : player.Pets.MinBy(p => { var at = p.Value.Walk.Position(now); return Distance(((int)at.X, (int)at.Y), to); }).Key;
        }
        run.Pet = petId;
        run.Target = id;
        run.TargetSince = run.Clock;
        if (await CosmeticsFeature.WalkPetTo(player, petId, to, () => CanCollect(player))) return true;
        run.SkipUntil[id] = run.Clock + RetryDelay;
        await Return(player, run);
        return false;
    }

    /// <summary>The pet goes back to its owner.</summary>
    static async Task Return(Player player, Run run)
    {
        uint? petId = run.Pet;
        run.Target = run.Pet = null;
        if (petId is uint id && !player.Closed && !player.LeavingArea)
            await CosmeticsFeature.WalkPetTo(player, id, Where(player, player.Clock.Elapsed.TotalSeconds), () => !player.Closed);
    }

    static async Task Command(IModContext mod, Player player, string[] args)
    {
        string action = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        if (action is "on" or "off")
        {
            lock (Gate)
            {
                if (action == "off") off.Add(KeyOf(player)); else off.Remove(KeyOf(player));
                Save(mod);
            }
            if (action == "off") await Return(player, Runs.GetValue(player, _ => new()));
        }
        bool on = On(player);
        await player.Commands!.Reply($"Pet Pickup is {(on ? "on" : "off")} for {Program.CharacterName(player)}: your pet "
            + (on ? $"fetches gold, currency and scarabs within {Range} cells (not the cheap ones a strict loot filter hides). /petpickup off to stop."
                  : "picks up nothing. /petpickup on to start again."));
    }

    /// <summary>Reads the save: <c>{ "off": ["&lt;character key&gt;", ...] }</c>.</summary>
    static void Load(IModContext mod)
    {
        var loaded = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            if (File.Exists(SavePath))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(SavePath));
                if (document.RootElement.TryGetProperty("off", out var keys) && keys.ValueKind == JsonValueKind.Array)
                    foreach (var key in keys.EnumerateArray())
                        if (key.ValueKind == JsonValueKind.String) loaded.Add(key.GetString()!);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            mod.Log($"Pet Pickup could not read {SavePath} ({ex.Message}); it is on for every character.");
        }
        lock (Gate) off = loaded;
    }

    /// <summary>Writes the save atomically. Call under <see cref="Gate"/>.</summary>
    static void Save(IModContext mod)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
            string temporary = SavePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(new { off = off.Order(StringComparer.Ordinal).ToArray() },
                new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, SavePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            mod.Log($"Pet Pickup could not save {SavePath}: {ex.Message}");
        }
    }
}
