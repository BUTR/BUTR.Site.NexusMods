using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Querying.Paging;

internal sealed partial class FilterTerm
{
    private const string OperatorsRegEx = @"(!@=\*|!_=\*|!_-=\*|!=\*|!@=|!_=|!_-=|==\*|@=\*|_=\*|_-=\*|==|!=|>=|<=|>|<|@=|_=|_-=)";

    [GeneratedRegex(@"(?<!\\)" + OperatorsRegEx)]
    private static partial Regex EscapeNegPatternForOper();

    [GeneratedRegex(@"(?<=\\)" + OperatorsRegEx)]
    private static partial Regex EscapePosPatternForOper();

    [GeneratedRegex(@"(?<!($|[^\\]|^)(\\\\)*?\\)\|")]
    private static partial Regex EscapedPipePattern();

    private static readonly HashSet<string> _escapedSequences = new()
    {
        @"\|",
        @"\\",
    };

    public string Operator { get; }
    public FilterOperator OperatorParsed { get; }

    public string[] Names { get; private set; }
    public string[] Values { get; private set; } = [];

    public bool OperatorIsCaseInsensitive { get; private set; }
    public bool OperatorIsNegated { get; private set; }

    public FilterTerm(string filter)
    {
        var filterSplits = EscapeNegPatternForOper().Split(filter).Select(t => t.Trim()).ToArray();

        Names = EscapedPipePattern().Split(filterSplits[0]).Select(t => t.Trim()).ToArray();

        if (filterSplits.Length > 2)
        {
            foreach (var match in EscapePosPatternForOper().Matches(filterSplits[2]))
            {
                var matchStr = match.ToString();
                filterSplits[2] = filterSplits[2].Replace('\\' + matchStr, matchStr);
            }

            Values = EscapedPipePattern().Split(filterSplits[2])
                .Select(UnEscape)
                .ToArray();
        }

        Operator = EscapeNegPatternForOper().Match(filter).Value;
        OperatorParsed = GetOperatorParsed(Operator);
        OperatorIsCaseInsensitive = Operator.EndsWith('*');
        OperatorIsNegated = OperatorParsed != FilterOperator.NotEquals && Operator.StartsWith('!');
    }

    private static string UnEscape(string escapedTerm)
        => _escapedSequences.Aggregate(escapedTerm,
            (current, sequence) => Regex.Replace(current, $@"(\\)({sequence})", "$2"));

    private static FilterOperator GetOperatorParsed(string @operator) => @operator.TrimEnd('*') switch
    {
        "==" => FilterOperator.Equals,
        "!=" => FilterOperator.NotEquals,
        "<" => FilterOperator.LessThan,
        ">" => FilterOperator.GreaterThan,
        ">=" => FilterOperator.GreaterThanOrEqualTo,
        "<=" => FilterOperator.LessThanOrEqualTo,
        "@=" or "!@=" => FilterOperator.Contains,
        "_=" or "!_=" => FilterOperator.StartsWith,
        "_-=" or "!_-=" => FilterOperator.EndsWith,
        _ => FilterOperator.Equals
    };
}