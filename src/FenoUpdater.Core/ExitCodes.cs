namespace FenoUpdater.Core;

/// <summary>CLI exit codes (SPEC §7). Part of the public contract: never renumber.</summary>
public static class ExitCodes
{
    public const int Ok = 0;
    public const int Error = 1;
    public const int UpdatesAvailable = 2;
    public const int RestartRequired = 3;
    public const int Partial = 4;
    public const int AdminRequired = 5;
}
