namespace BUTR.Site.NexusMods.Application.ModuleManifests;

/// <summary>
/// The parsing service could not be reached, or answered that it is down or overloaded (408, 429, 5xx). Every file
/// would fail the same way: callers stop the run and record no attempt or marker for the file at hand.
/// </summary>
public sealed class ParsingUnavailableException : Exception
{
    public ParsingUnavailableException(string message) : base(message) { }
    public ParsingUnavailableException(string message, Exception innerException) : base(message, innerException) { }
}
