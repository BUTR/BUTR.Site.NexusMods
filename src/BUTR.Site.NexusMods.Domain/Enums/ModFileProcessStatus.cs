namespace BUTR.Site.NexusMods.Domain.Enums;

public enum ModFileProcessStatus
{
    NoModules = 0,

    HasModules = 1,

    Failed = 2,

    // Seen but not attempted: the provider has not published the downloadable form yet. Keeps the file (and its mod)
    // pending without spending the failure budget.
    Deferred = 3,
}