namespace UiAutomation.Core.Models;

public sealed class ScrollRequest
{
    public UiScrollAmount VerticalAmount { get; init; } = UiScrollAmount.NoAmount;
    public UiScrollAmount HorizontalAmount { get; init; } = UiScrollAmount.NoAmount;
}
