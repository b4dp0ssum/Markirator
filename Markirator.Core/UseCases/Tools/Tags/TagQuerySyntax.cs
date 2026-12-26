using System.Text.RegularExpressions;

namespace Markirator.Core.UseCases.Tools.Tags;

/// <summary>
/// Tag and attribute filter: NOT, AND (or a comma), OR, @name, and @name = value.
/// </summary>
public static class TagQuerySyntax
{
    // Quotes protect operators and separators within a tag. \" and \\ are escape sequences.
    private static readonly Regex Separators = new(
        "\"(?:\\\\.|[^\"\\\\])*\"|\\b(?:AND|OR|NOT)\\b|[,()=]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex TokenSeparators = new(
        Separators.ToString() + "|@",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string QuoteTag(string tag) =>
        $"\"{tag.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

    /// <summary>Start of the last tag for autocomplete, including unclosed quotes.</summary>
    public static int GetCompletionStart(string query)
    {
        var start = 0;
        var previousEnd = 0;
        foreach (Match match in Separators.Matches(query))
        {
            if (query[previousEnd..match.Index].Contains('"'))
                break;
            previousEnd = match.Index + match.Length;
            if (match.Value[0] == '"')
                continue;
            start = match.Index + match.Length;
        }

        while (start < query.Length && char.IsWhiteSpace(query[start]))
            start++;
        return start;
    }

    internal abstract record Node;
    internal sealed record Tag(string Value) : Node;
    internal sealed record Attribute(string Name, string? Value) : Node;
    internal sealed record Not(Node Operand) : Node;
    internal sealed record Binary(Node Left, Node Right, bool IsOr) : Node;

    internal static Node? Parse(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return null;
        if (expression.Length > 8192)
            throw new FormatException("Tag expression is too long (maximum 8192 characters).");
        return new Parser(expression).Parse();
    }

    private sealed class Parser
    {
        private readonly List<(string Kind, string Value, int Position)> _tokens = [];
        private int _index;
        private int _depth;

        public Parser(string expression)
        {
            var position = 0;
            while (position < expression.Length)
            {
                if (char.IsWhiteSpace(expression[position]))
                {
                    position++;
                    continue;
                }

                var start = position;
                if (expression[position] == '"')
                {
                    position++;
                    var value = new System.Text.StringBuilder();
                    while (position < expression.Length && expression[position] != '"')
                    {
                        var c = expression[position++];
                        if (c == '\\')
                        {
                            if (position == expression.Length || expression[position] is not ('\\' or '"'))
                                throw Error(position, "Use \\\" or \\\\ inside quoted tags.");
                            c = expression[position++];
                        }
                        value.Append(c);
                    }
                    if (position == expression.Length)
                        throw Error(start, "Missing closing quote.");
                    position++;
                    _tokens.Add(("tag", value.ToString(), start));
                    continue;
                }

                var separator = TokenSeparators.Match(expression, position);
                if (separator.Success && separator.Index == position)
                {
                    var kind = separator.Value.ToUpperInvariant();
                    _tokens.Add((kind == "," ? "AND" : kind, separator.Value, position));
                    position += separator.Length;
                    continue;
                }

                var end = separator.Success ? separator.Index : expression.Length;
                // A quote starts a separate token even after an unquoted tag.
                var quote = expression.IndexOf('"', position);
                if (quote >= 0 && quote < end)
                    end = quote;
                var tag = expression[position..end].Trim();
                _tokens.Add(("tag", tag, start));
                position = end;
            }
            _tokens.Add(("end", "", expression.Length));
        }

        private string Kind => _tokens[_index].Kind;

        public Node Parse()
        {
            var result = ParseOr();
            if (Kind != "end")
                throw Error(_tokens[_index].Position, "Expected AND, OR or the end of the expression.");
            return result;
        }

        private Node ParseOr()
        {
            var node = ParseAnd();
            while (Kind == "OR")
            {
                _index++;
                node = new Binary(node, ParseAnd(), true);
            }
            return node;
        }

        private Node ParseAnd()
        {
            var node = ParseOperand();
            while (Kind == "AND")
            {
                _index++;
                node = new Binary(node, ParseOperand(), false);
            }
            return node;
        }

        private Node ParseOperand()
        {
            if (++_depth > 100)
                throw Error(_tokens[_index].Position, "Expression nesting is too deep.");
            try
            {
                if (Kind == "NOT")
                {
                    _index++;
                    return new Not(ParseOperand());
                }
                if (Kind == "(")
                {
                    _index++;
                    var node = ParseOr();
                    if (Kind != ")")
                        throw Error(_tokens[_index].Position, "Missing closing parenthesis.");
                    _index++;
                    return node;
                }
                if (Kind == "@")
                {
                    _index++;
                    if (Kind != "tag" || string.IsNullOrWhiteSpace(_tokens[_index].Value))
                        throw Error(_tokens[_index].Position, "Expected an attribute name after @.");
                    var name = _tokens[_index++].Value;
                    string? value = null;
                    if (Kind == "=")
                    {
                        _index++;
                        if (Kind != "tag")
                            throw Error(_tokens[_index].Position, "Expected an attribute value after =.");
                        value = _tokens[_index++].Value;
                    }
                    return new Attribute(name, value);
                }
                if (Kind != "tag")
                    throw Error(_tokens[_index].Position, "Expected a tag, @attribute, NOT or an opening parenthesis.");
                if (string.IsNullOrWhiteSpace(_tokens[_index].Value))
                    throw Error(_tokens[_index].Position, "A tag cannot be empty.");
                return new Tag(_tokens[_index++].Value);
            }
            finally
            {
                _depth--;
            }
        }

        private static FormatException Error(int position, string message) =>
            new($"Invalid tag expression at position {position + 1}: {message}");
    }
}
