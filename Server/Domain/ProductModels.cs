using System.Globalization;

namespace Mavio.Flow.Domain;

public sealed class ProductConflict(string message) : Exception(message);
public sealed record Metric(string Label, string Value, string Note);
public sealed record ChartDatum(string Label, int Value);
public sealed record Activity(DateTimeOffset At, string Action, string Detail);
public sealed record Row(string Id, Dictionary<string, string> Values);
public sealed record Option(string Value, string Label);
public sealed record CustomField(string Key, string Label, string Type, bool Required);
public sealed record Dashboard(IReadOnlyList<Metric> Metrics, IReadOnlyList<ChartDatum> Chart,
    Dictionary<string, Row[]> Tables, Dictionary<string, Option[]> Options, Dictionary<string, CustomField[]> Fields);

internal static class Input
{
    public static string Text(this Dictionary<string, string> fields, string key, int max = 120, bool optional = false)
    {
        var value = fields.GetValueOrDefault(key)?.Trim() ?? "";
        if ((!optional && value.Length == 0) || value.Length > max) throw new ProductConflict($"Check the value for {key}.");
        return value;
    }

    public static decimal Money(this Dictionary<string, string> fields, string key) =>
        decimal.TryParse(fields.Text(key), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            && amount >= 0 && amount <= 100_000_000m ? amount : throw new ProductConflict($"Enter a valid amount for {key}.");

    public static string Csv(string value)
    {
        if (value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@' || value.StartsWith('\t') || value.StartsWith('\r'))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public static Row Row(string id, params (string Key, string Value)[] values) => new(id, values.ToDictionary(x => x.Key, x => x.Value));
    public static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
