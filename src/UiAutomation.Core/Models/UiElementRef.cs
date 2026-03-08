namespace UiAutomation.Core.Models;

public sealed class UiElementRef
{
    public IntPtr WindowHandle { get; init; }
    public string NodeId { get; init; } = string.Empty;
    public string XPath { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string AutomationId { get; init; } = string.Empty;
    public string ControlType { get; init; } = string.Empty;
}
