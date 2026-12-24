using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using GameServer.Core.Trade;

/// <summary>
/// Faustus's Currency Exchange frozen at Allflame (3.29) mid-league prices, with unlimited stock (owner, December 21:
/// live prices came from the current league, and Faustus ran out after three Chisels of Avarice). The prices are
/// poe.ninja's exchange medians from August 14 to September 4 (<c>allflame-prices.json</c>, by item name); items Allflame's
/// exchange did not list (mostly rare divination cards) keep the live league's price, converted at its Divine Orb rate.
/// Live Economy publishes its own prices every hour, so it must be turned off for these to stay.
/// </summary>
static class AllflameEconomy
{
    const string League = "Allflame", PricesFile = "allflame-prices.json", LiveEconomy = "liveeconomy";

    internal static void Register(IModContext mod)
    {
        if (ModHost.RankOf(LiveEconomy) is not null)
        {
            mod.Log("Allflame economy: Live Economy is on and replaces these prices every hour; turn it off with /mod_disable liveeconomy.");
            return;
        }
        // No volume limit: every order at the market's ratio fills at once, as much as the player wants; one asking more
        // never fills, since frozen prices never move toward it. A patient order fills only up to the price itself
        // (PatientRange 0.5), so unlimited stock cannot be farmed by buying and selling inside the spread. Frozen prices
        // never grow too old.
        ExchangeRateStore.Use(mod.Manifest.Id, new ExchangeOptions(OrderSlots: 20, VolumeShare: 0, PatientRange: 0.5, MaxRateAgeDays: 36500));
        var table = JsonSerializer.Deserialize<Dictionary<string, double[]>>(File.ReadAllText(Path.Combine(mod.Folder, PricesFile)))
            ?? new Dictionary<string, double[]>();
        var prices = new Dictionary<string, ExchangePrice>(StringComparer.Ordinal);
        // By name: a name can stand for several item types (a currency and its stash-tab or quest twin); each gets the price.
        foreach (var type in Program.Items.All)
            if (table.TryGetValue(type.Name, out var price) && price is [var chaos, var volume, ..] && chaos > 0)
                prices[type.Id] = new(chaos, Math.Max(1, volume));
        long hour = ExchangeRates.QuantizeHour(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var rates = new ExchangeRates(hour, League, new Dictionary<string, Dictionary<string, ExchangePrice>>(StringComparer.Ordinal)
        {
            [ExchangeRates.Standard] = prices,
            [League] = prices,
        });
        ExchangeRateStore.Publish(JsonSerializer.Serialize(rates, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        mod.Log($"Allflame economy: Faustus trades {prices.Count} item types at Allflame mid-league prices, unlimited stock.");
    }
}
