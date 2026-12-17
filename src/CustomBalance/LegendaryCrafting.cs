#if !CUSTOMBALANCE_CLIENT
using GameServer.Core.Protocol.Instance;
using System.Runtime.CompilerServices;
#endif

internal static class LegendaryCrafting
{
    internal const string CurrencyId = "Metadata/Items/Currency/CustomBalanceLegendaryOrb";
    internal const string CurrencyName = "Orb of Legendary Imprinting";
    internal const int ShieldRecoveryPercent = 35;
    internal const int BenchPrice = 400;
    internal const string BenchMessagePrefix = "CBLEG1|";
    internal const string BenchCommand = "/nm legendary";
    internal const ushort VitalGuardHash = 61001;
    internal const ushort AegisRenewalHash = 61005;
    internal const ushort ReturningVolleyHash = 61015;
    internal const ushort WandRicochetHash = 61016;

#if !CUSTOMBALANCE_CLIENT
    readonly record struct Imprint(string Id, string Name, ushort Hash, string Template, uint StatId, int Value);

    static readonly Imprint[] Implicits =
    [
        new("VitalGuard", "Vital Guard", VitalGuardHash, "SynthesisImplicitLifeOnBlock1_",
            Stat.RecoverPctOfMaximumLifeOnBlock, ShieldRecoveryPercent),
        new("AegisRenewal", "Aegis Renewal", AegisRenewalHash, "SynthesisImplicitEnergyShieldOnBlock1",
            Stat.EnergyShieldPctGainedOnBlock, ShieldRecoveryPercent),
        new("ReturningVolley", "Returning Volley", ReturningVolleyHash, "VillageReturningProjectiles",
            Stat.AttackProjectilesReturn, 1),
        new("WandRicochet", "Wand Ricochet", WandRicochetHash, "VillageReturningProjectiles",
            Stat.AttacksNumOfAdditionalChains, 1),
    ];

    internal static void Register(IModContext mod, bool testEnergyShield)
    {
        var catalog = Program.Items;
        var stockCurrency = catalog.Find(CurrencyEffects.ChaosOrb)
            ?? throw new InvalidOperationException("Missing the Chaos Orb template.");
        uint currencyHash = ItemCatalog.ComputeHash32(CurrencyId);
        if (catalog.ByHash(currencyHash) is not null || Implicits.Any(implicitMod => catalog.Mods.ByHash(implicitMod.Hash) is not null))
            throw new InvalidOperationException("Legendary Crafting requires free item and modifier identifiers.");

        Client.OnCommand(mod.Manifest.Id, HandleBenchCommand);
        foreach (var implicitMod in Implicits)
            RegisterImplicit(mod, implicitMod);

        ItemCatalog.RegisterOverlay(mod.Manifest.Id, stockCurrency with
        {
            Row = -1,
            Id = CurrencyId,
            Hash = currencyHash,
            Name = CurrencyName,
        });

        GameEvents.ItemCurrencyEffect.Add(mod.Manifest.Id, (player, currency) =>
        {
            if (currency.Hash != currencyHash) return null;
            var items = Game.ItemsFor(player);
            var rolls = Game.RollsFor(player);
            return (target, _) =>
            {
                if (target.Rarity != ItemRarity.Rare || !rolls.Modifiable(target)) return null;
                ushort hash = ForItemClass(items.ByHash(target.TypeHash)?.Class, testEnergyShield);
                return hash == 0 ? null : ApplyImprint(target, hash);
            };
        });
    }

    sealed class BenchPreview
    {
        internal Item? Item;
        internal uint Id;
        internal uint Revision;
    }

    static readonly ConditionalWeakTable<Player, BenchPreview> BenchPreviews = new();

    static async Task<bool> HandleBenchCommand(IClientChannel channel, string command)
    {
        var words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length > 0 && words[0].Equals(Client.CommandPrefix, StringComparison.OrdinalIgnoreCase))
            words = words[1..];
        if (words.Length == 0 || !words[0].Equals("legendary", StringComparison.OrdinalIgnoreCase)) return false;

        var player = channel.Player;
        bool ui = words.Length >= 2 && words[1] is "state" or "commit";
        if (!player.BenchOpen || player.CraftingBenchObject == 0 || !Program.LeagueFor(player).Rules.CraftingBench)
        {
            if (ui) await channel.SendChat(BenchMessagePrefix + "0|0|0|0|0|4");
            else await channel.SendChat("Open the Crafting Bench to use Legendary Implicits.");
            return true;
        }

        var catalog = Game.ItemsFor(player);
        if (catalog.Find(CurrencyEffects.DivineOrb) is not { } divine) return true;
        var items = Game.ItemsOf(player);
        var stash = Game.PersonalStashOf(player);
        long Balance() => (long)items.Count(PlayerInventories.MainInventory, divine.Hash) + stash.CountOf(divine.Hash);

        const byte row = PlayerInventories.CraftingBench;
        var target = items.Items(row).SingleOrDefault();
        var preview = BenchPreviews.GetOrCreateValue(player);
        if (words is [_, "state"])
        {
            await ReplyState(0);
            return true;
        }

        if (words is [_, "balance"])
        {
            await channel.SendChat($"Legendary Implicits: {Balance()} / {BenchPrice} Divine Orbs available.");
            return true;
        }

        bool commit = words.Length == 5 && words[1] == "commit";
        bool manual = words.Length == 4 && words[1] == "apply";
        if ((!commit && !manual) || !uint.TryParse(words[2], out uint itemId) ||
            !ushort.TryParse(words[3], out ushort hash))
        {
            await Refuse(3, "Usage: /nm legendary apply <bench item ID> <implicit ID>");
            return true;
        }

        if (target is null || target.Id != itemId || !Compatible(target.Item, hash) ||
            commit && (!uint.TryParse(words[4], out uint revision) || revision != preview.Revision ||
                !ReferenceEquals(target.Item, preview.Item) || target.Id != preview.Id))
        {
            await Refuse(3, "The bench item changed or the implicit is incompatible.");
            return true;
        }

        if (Balance() < BenchPrice)
        {
            await InsufficientFunds();
            return true;
        }

        var crafted = await Program.WorldOf(player).CraftInSlot(row, item =>
            player.BenchOpen && items.Items(row).SingleOrDefault()?.Id == itemId &&
            ReferenceEquals(item, target.Item) && Compatible(item, hash) && ApplyImprint(item, hash) is { } result
                ? new CraftResult(result, [(divine.Hash, BenchPrice)]) : null, "legendary implicit");
        if (crafted is not null)
        {
            await Game.RefreshBenchBalance(player);
            await Refuse(1, $"Legendary implicit applied for {BenchPrice} Divine Orbs.");
        }
        else if (Balance() < BenchPrice) await InsufficientFunds();
        else await Refuse(3, "Legendary craft refused. Check the item in the bench and the selected implicit.");
        return true;

        bool Compatible(Item item, ushort effect) =>
            item.Rarity == ItemRarity.Rare && Game.RollsFor(player).Modifiable(item) &&
            IsCompatible(catalog.ByHash(item.TypeHash)?.Class, effect);

        Task Refuse(int code, string message) => ui ? ReplyState(code) : channel.SendChat(message);
        Task InsufficientFunds() => Refuse(2,
            $"Not enough Divine Orbs. You need {BenchPrice}; you have {Balance()} in your inventory and stash.");

        Task ReplyState(int code)
        {
            var current = items.Items(row).SingleOrDefault();
            uint currentId = current?.Id ?? 0;
            if (!ReferenceEquals(preview.Item, current?.Item) || preview.Id != currentId)
            {
                preview.Item = current?.Item;
                preview.Id = currentId;
                preview.Revision++;
            }

            int mask = 0;
            ushort existing = 0;
            if (current is not null)
            {
                for (int i = 0; i < Implicits.Length; i++)
                    if (Compatible(current.Item, Implicits[i].Hash)) mask |= 1 << i;
                existing = current.Item.Mods.FirstOrDefault(affix => affix.Section == ModSection.Implicit &&
                    Implicits.Any(implicitMod => implicitMod.Hash == affix.Hash))?.Hash ?? 0;
            }
            return channel.SendChat(FormattableString.Invariant(
                $"{BenchMessagePrefix}{Balance()}|{currentId}|{mask}|{existing}|{preview.Revision}|{code}"));
        }
    }

    static bool IsCompatible(string? itemClass, ushort hash) => itemClass switch
    {
        "Shield" => hash is VitalGuardHash or AegisRenewalHash,
        "Bow" => hash == ReturningVolleyHash,
        "Wand" => hash == WandRicochetHash,
        _ => false,
    };

    internal static ushort ForItemClass(string? itemClass, bool testEnergyShield) => itemClass switch
    {
        "Shield" => testEnergyShield ? AegisRenewalHash : VitalGuardHash,
        "Bow" => ReturningVolleyHash,
        "Wand" => WandRicochetHash,
        _ => 0,
    };

    static void RegisterImplicit(IModContext mod, Imprint implicitMod)
    {
        var template = Program.Items.Mods.ById(implicitMod.Template)
            ?? throw new InvalidOperationException($"Missing legendary implicit template: {implicitMod.Template}.");
        ModCatalog.RegisterOverlay(mod.Manifest.Id, template with
        {
            Row = -implicitMod.Hash,
            Id = "CustomBalance" + implicitMod.Id,
            Hash = implicitMod.Hash,
            Name = implicitMod.Name,
            Ranges = null,
            Stats = [new ModCatalog.ModStat(implicitMod.StatId, implicitMod.Value, implicitMod.Value)],
            SpawnWeights = [],
            GenerationWeights = [],
        });
    }

    internal static Item? ApplyImprint(Item target, ushort hash)
    {
        var chosen = Array.Find(Implicits, mod => mod.Hash == hash);
        if (chosen.Hash == 0 || target.Mods.Any(affix => affix.Section == ModSection.Implicit && affix.Hash == hash))
            return null;
        return target with
        {
            Mods = [.. target.Mods.Where(affix => affix.Section != ModSection.Implicit ||
                !Implicits.Any(mod => mod.Hash == affix.Hash)),
                new ItemMod(ModSection.Implicit, hash, [chosen.Value])],
        };
    }
#endif
}
