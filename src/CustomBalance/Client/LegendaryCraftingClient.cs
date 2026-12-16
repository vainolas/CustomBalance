using LocalExile.Client.Sdk;

internal static class LegendaryCraftingClient
{
    internal static void Register(IClientContext context)
    {
        string path = LegendaryCrafting.CurrencyId + ".it";
        var files = context.Game.Files;
        if (!files.Exists(path))
            context.TrackDisposable(files.RegisterVirtualTextFile(
                path, "version 3\r\nextends \"Metadata/Items/Currency/StackableCurrency\"\r\n", priority: 50));
    }
}
