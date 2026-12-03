// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;

namespace MettlerToledo.Labs.Experiments.Converters.Xml;

/// <summary>
/// An end condition of the schema, one or two comparisons of a trend with a value.
/// It is parsed from the in fix text of an expression.
/// </summary>
internal sealed class EndCondition
{
    private const string And = " & ";
    private const string Or = " | ";

    private static readonly (string Text, string SchemaOperator)[] ComparisonOperators =
    {
        ("≥", ">="),
        ("≤", "<="),
        (">", ">"),
        ("<", "<"),
    };

    private EndCondition(IReadOnlyList<Comparison> comparisons, string booleanOperator)
    {
        Comparisons = comparisons;
        BooleanOperator = booleanOperator;
    }

    private IReadOnlyList<Comparison> Comparisons { get; }

    private string BooleanOperator { get; }

    /// <summary>
    /// Parses the expression, returns null when it is not one or two comparisons of the schema.
    /// </summary>
    public static EndCondition? Parse(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            return null;
        }

        var andParts = expression.Split(new[] { And }, StringSplitOptions.None);
        var orParts = expression.Split(new[] { Or }, StringSplitOptions.None);
        if (andParts.Length > 1 && orParts.Length > 1)
        {
            return null;
        }

        var (parts, booleanOperator) = orParts.Length > 1 ? (orParts, "Or") : (andParts, "And");
        if (parts.Length > 2)
        {
            return null;
        }

        var comparisons = parts.Select(ParseComparison).ToList();
        return comparisons.All(comparison => comparison is not null)
            ? new EndCondition(comparisons.OfType<Comparison>().ToList(), booleanOperator)
            : null;
    }

    public async Task Write(XmlWriter writer, string elementName)
    {
        await writer.WriteStartElementAsync(elementName);
        if (Comparisons.Count > 1)
        {
            await writer.WriteAttribute("ConditionsBooleanOperator", BooleanOperator);
        }

        for (var index = 0; index < Comparisons.Count; index++)
        {
            var comparison = Comparisons[index];
            await writer.WriteStartElementAsync($"Condition{index + 1}");
            await writer.WriteAttribute("TrendExpression", comparison.Trend);
            await writer.WriteAttribute("ComparisonOperator", comparison.Operator);
            await writer.WriteAttribute("ValueExpression", comparison.Value);
            await writer.WriteEndElementAsync();
        }

        await writer.WriteEndElementAsync();
    }

    private static Comparison? ParseComparison(string text)
    {
        if (text.Contains('='))
        {
            return null;
        }

        var found = ComparisonOperators
            .Select(comparisonOperator => (comparisonOperator.SchemaOperator, Parts: text.Split(new[] { comparisonOperator.Text }, StringSplitOptions.None)))
            .Where(split => split.Parts.Length > 1)
            .ToList();

        if (found.Count != 1 || found[0].Parts.Length != 2)
        {
            return null;
        }

        var trend = found[0].Parts[0].Trim();
        var value = found[0].Parts[1].Trim();
        return trend.Length > 0 && value.Length > 0 ? new Comparison(trend, found[0].SchemaOperator, value) : null;
    }

    private record struct Comparison(string Trend, string Operator, string Value);
}
