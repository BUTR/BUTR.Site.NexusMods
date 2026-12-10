namespace BUTR.Site.NexusMods.Application.ModuleManifests;

/// <summary>
/// The parsing service took the request but no answer came back: the connection broke off (the service died on the
/// file, e.g. out of memory) or the client timeout ran out. The file's failure, counted against its attempts, never
/// transient, even though the inner exception is a network one.
/// </summary>
public sealed class ParsingInterruptedException : Exception
{
    public ParsingInterruptedException(string message, Exception innerException) : base(message, innerException) { }
}
