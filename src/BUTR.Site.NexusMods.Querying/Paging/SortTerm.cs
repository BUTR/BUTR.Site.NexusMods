namespace BUTR.Site.NexusMods.Querying.Paging;

internal sealed class SortTerm
{
    public string Name => _sort.StartsWith('-') ? _sort.Substring(1) : _sort;
    public bool Descending => _sort.StartsWith('-');

    private readonly string _sort;

    public SortTerm(string sort)
    {
        _sort = sort;
    }
}