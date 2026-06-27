namespace IDA.LogAggregator.Api.Services;

public sealed record StreamFilter(string? Level, string? Host, string? Contains)
{
    public bool Matches(string level, string host, string message)
    {
        if (!string.IsNullOrWhiteSpace(Level) && !string.Equals(Level, level, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrWhiteSpace(Host) && !string.Equals(Host, host, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrWhiteSpace(Contains) && (message?.IndexOf(Contains, StringComparison.OrdinalIgnoreCase) ?? -1) < 0) return false;
        return true;
    }
}

