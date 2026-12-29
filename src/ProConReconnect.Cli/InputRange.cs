namespace ProConReconnect.Cli;

internal sealed record InputRange(int Maximum, string Error)
{
    internal int Parse(string? text)
    {
        bool valid = int.TryParse(text, out int number) && number >= 1 && number <= Maximum;
        if (!valid) throw new ArgumentException(Error);
        return number;
    }
}
