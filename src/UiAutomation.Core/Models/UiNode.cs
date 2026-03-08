namespace UiAutomation.Core.Models;

public sealed class UiNode
{
    public string NodeId { get; init; } = string.Empty;
    public string XPath { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string AutomationId { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
    public string ClassName { get; init; } = string.Empty;
    public string ControlType { get; init; } = string.Empty;
    public bool IsEnabled { get; init; }
    public bool IsOffscreen { get; init; }
    public string BoundingRect { get; init; } = string.Empty;
    public List<UiNode> Children { get; init; } = [];

    public override string ToString()
    {
        if (!string.IsNullOrWhiteSpace(Name))
        {
            return $"{ControlType} - {Name}";
        }

        if (!string.IsNullOrWhiteSpace(AutomationId))
        {
            return $"{ControlType} - {AutomationId}";
        }

        return ControlType;
    }
}
