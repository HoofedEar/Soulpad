namespace Soulpad.Models;

public record AutoSaveOption(int DelayMs, string Label)
{
    public override string ToString() => Label;
}
