using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using UiAutomation.Core.Models;

namespace UiAutomation.Core;

public sealed class UiAutomationService : IUiAutomationService
{
    private const int MaxDepth = 16;
    private const int MaxNodeCount = 3000;

    public IReadOnlyList<UiWindowInfo> GetTopLevelWindows()
    {
        try
        {
            var root = AutomationElement.RootElement;
            var condition = new PropertyCondition(
                AutomationElement.ControlTypeProperty,
                ControlType.Window);

            var windows = root.FindAll(TreeScope.Children, condition);
            var results = new List<UiWindowInfo>(windows.Count);

            for (var index = 0; index < windows.Count; index++)
            {
                var element = windows[index];
                var hwnd = SafeGet(() => element.Current.NativeWindowHandle);

                if (hwnd == 0)
                {
                    continue;
                }

                results.Add(new UiWindowInfo
                {
                    Hwnd = new IntPtr(hwnd),
                    Title = SafeGet(() => element.Current.Name, string.Empty),
                    ClassName = SafeGet(() => element.Current.ClassName, string.Empty),
                    ProcessId = SafeGet(() => element.Current.ProcessId)
                });
            }

            return results
                .OrderBy(window => string.IsNullOrWhiteSpace(window.Title))
                .ThenBy(window => window.Title, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(window => window.ProcessId)
                .ToList();
        }
        catch (Exception ex)
        {
            return
            [
                new UiWindowInfo
                {
                    Hwnd = IntPtr.Zero,
                    Title = $"Failed to enumerate windows: {ex.Message}",
                    ClassName = string.Empty,
                    ProcessId = 0
                }
            ];
        }
    }

    public UiNode GetWindowTree(IntPtr hwnd)
    {
        var rootElement = TryFromHandle(hwnd);
        if (rootElement is null)
        {
            return CreateUnavailableNode(hwnd, "Window handle could not be resolved.");
        }

        var visitedNodeCount = 0;
        var rootControlType = GetControlTypeName(rootElement);
        var rootXPath = $"/{rootControlType}[1]";

        return BuildNode(rootElement, rootXPath, ref visitedNodeCount, 0);
    }

    public UiActionResult InvokeAction(UiElementRef elementRef)
    {
        var element = ResolveElement(elementRef);
        if (element is null)
        {
            return UiActionResult.Fail("Element could not be resolved.");
        }

        try
        {
            if (!element.TryGetCurrentPattern(InvokePattern.Pattern, out var patternObject) ||
                patternObject is not InvokePattern invokePattern)
            {
                return UiActionResult.Fail("InvokePattern is not available.");
            }

            invokePattern.Invoke();
            return UiActionResult.Ok("Invoke executed.");
        }
        catch (Exception ex)
        {
            return UiActionResult.Fail($"Invoke failed: {ex.Message}");
        }
    }

    public UiActionResult SelectionItemAction(UiElementRef elementRef, SelectionItemCommand command)
    {
        var element = ResolveElement(elementRef);
        if (element is null)
        {
            return UiActionResult.Fail("Element could not be resolved.");
        }

        try
        {
            if (!element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var patternObject) ||
                patternObject is not SelectionItemPattern selectionPattern)
            {
                return UiActionResult.Fail("SelectionItemPattern is not available.");
            }

            switch (command)
            {
                case SelectionItemCommand.Select:
                    selectionPattern.Select();
                    return UiActionResult.Ok("Select executed.");
                case SelectionItemCommand.AddToSelection:
                    selectionPattern.AddToSelection();
                    return UiActionResult.Ok("AddToSelection executed.");
                case SelectionItemCommand.RemoveFromSelection:
                    selectionPattern.RemoveFromSelection();
                    return UiActionResult.Ok("RemoveFromSelection executed.");
                default:
                    return UiActionResult.Fail("Unsupported selection command.");
            }
        }
        catch (Exception ex)
        {
            return UiActionResult.Fail($"Selection action failed: {ex.Message}");
        }
    }

    public UiActionResult ScrollAction(UiElementRef elementRef, ScrollRequest request)
    {
        var element = ResolveElement(elementRef);
        if (element is null)
        {
            return UiActionResult.Fail("Element could not be resolved.");
        }

        try
        {
            if (!element.TryGetCurrentPattern(ScrollPattern.Pattern, out var patternObject) ||
                patternObject is not ScrollPattern scrollPattern)
            {
                return UiActionResult.Fail("ScrollPattern is not available.");
            }

            scrollPattern.Scroll(
                ToAutomationScrollAmount(request.HorizontalAmount),
                ToAutomationScrollAmount(request.VerticalAmount));

            return UiActionResult.Ok("Scroll executed.");
        }
        catch (Exception ex)
        {
            return UiActionResult.Fail($"Scroll failed: {ex.Message}");
        }
    }

    private static UiNode CreateUnavailableNode(IntPtr hwnd, string message)
    {
        return new UiNode
        {
            NodeId = $"hwnd:{hwnd.ToInt64()}",
            XPath = "/Unavailable[1]",
            Name = message,
            Text = message,
            Value = string.Empty,
            ClassName = string.Empty,
            ControlType = "Unavailable",
            BoundingRect = string.Empty,
            Children = []
        };
    }

    private UiNode BuildNode(AutomationElement element, string xpath, ref int visitedNodeCount, int depth)
    {
        visitedNodeCount++;

        var node = new UiNode
        {
            NodeId = xpath,
            XPath = xpath,
            Name = SafeGet(() => element.Current.Name, string.Empty),
            AutomationId = SafeGet(() => element.Current.AutomationId, string.Empty),
            Text = GetText(element),
            Value = GetValue(element),
            ClassName = SafeGet(() => element.Current.ClassName, string.Empty),
            ControlType = GetControlTypeName(element),
            IsEnabled = SafeGet(() => element.Current.IsEnabled),
            IsOffscreen = SafeGet(() => element.Current.IsOffscreen),
            BoundingRect = GetBoundingRect(element),
            Children = []
        };

        if (depth >= MaxDepth || visitedNodeCount >= MaxNodeCount)
        {
            return node;
        }

        var siblingCounter = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var child = GetFirstChild(element);

        while (child is not null)
        {
            if (visitedNodeCount >= MaxNodeCount)
            {
                break;
            }

            var controlType = GetControlTypeName(child);
            siblingCounter.TryGetValue(controlType, out var count);
            count++;
            siblingCounter[controlType] = count;

            var childXPath = $"{xpath}/{controlType}[{count}]";
            node.Children.Add(BuildNode(child, childXPath, ref visitedNodeCount, depth + 1));
            child = GetNextSibling(child);
        }

        return node;
    }

    private AutomationElement? ResolveElement(UiElementRef elementRef)
    {
        var root = TryFromHandle(elementRef.WindowHandle);
        if (root is null)
        {
            return null;
        }

        var byXPath = TryResolveByXPath(root, elementRef.XPath);
        if (byXPath is not null)
        {
            return byXPath;
        }

        return TryResolveByDescriptor(root, elementRef);
    }

    private AutomationElement? TryResolveByXPath(AutomationElement root, string xpath)
    {
        if (string.IsNullOrWhiteSpace(xpath))
        {
            return null;
        }

        var segments = ParseXPath(xpath);
        if (segments.Count == 0)
        {
            return null;
        }

        var rootSegment = segments[0];
        var rootControlType = GetControlTypeName(root);
        if (!string.Equals(rootSegment.ControlType, rootControlType, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var current = root;

        for (var index = 1; index < segments.Count; index++)
        {
            current = FindChildBySegment(current, segments[index]);
            if (current is null)
            {
                return null;
            }
        }

        return current;
    }

    private AutomationElement? TryResolveByDescriptor(AutomationElement root, UiElementRef elementRef)
    {
        if (string.IsNullOrWhiteSpace(elementRef.Name) &&
            string.IsNullOrWhiteSpace(elementRef.AutomationId) &&
            string.IsNullOrWhiteSpace(elementRef.ControlType))
        {
            return null;
        }

        var pending = new Queue<AutomationElement>();
        pending.Enqueue(root);

        while (pending.Count > 0)
        {
            var current = pending.Dequeue();

            if (MatchesDescriptor(current, elementRef))
            {
                return current;
            }

            var child = GetFirstChild(current);
            while (child is not null)
            {
                pending.Enqueue(child);
                child = GetNextSibling(child);
            }
        }

        return null;
    }

    private static bool MatchesDescriptor(AutomationElement element, UiElementRef elementRef)
    {
        var nameMatches = string.IsNullOrWhiteSpace(elementRef.Name) ||
                          string.Equals(
                              SafeGet(() => element.Current.Name, string.Empty),
                              elementRef.Name,
                              StringComparison.CurrentCulture);

        var automationIdMatches = string.IsNullOrWhiteSpace(elementRef.AutomationId) ||
                                  string.Equals(
                                      SafeGet(() => element.Current.AutomationId, string.Empty),
                                      elementRef.AutomationId,
                                      StringComparison.Ordinal);

        var controlTypeMatches = string.IsNullOrWhiteSpace(elementRef.ControlType) ||
                                 string.Equals(
                                     GetControlTypeName(element),
                                     elementRef.ControlType,
                                     StringComparison.OrdinalIgnoreCase);

        return nameMatches && automationIdMatches && controlTypeMatches;
    }

    private static AutomationElement? FindChildBySegment(AutomationElement parent, XPathSegment segment)
    {
        var child = GetFirstChild(parent);
        var index = 0;

        while (child is not null)
        {
            if (string.Equals(GetControlTypeName(child), segment.ControlType, StringComparison.OrdinalIgnoreCase))
            {
                index++;
                if (index == segment.Index)
                {
                    return child;
                }
            }

            child = GetNextSibling(child);
        }

        return null;
    }

    private static List<XPathSegment> ParseXPath(string xpath)
    {
        var segments = new List<XPathSegment>();
        foreach (var part in xpath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var match = Regex.Match(part, @"^(?<type>[^\[]+)\[(?<index>\d+)\]$");
            if (!match.Success)
            {
                return [];
            }

            segments.Add(new XPathSegment(
                match.Groups["type"].Value,
                int.Parse(match.Groups["index"].Value, CultureInfo.InvariantCulture)));
        }

        return segments;
    }

    private static AutomationElement? TryFromHandle(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return AutomationElement.FromHandle(hwnd);
        }
        catch
        {
            return null;
        }
    }

    private static string GetText(AutomationElement element)
    {
        try
        {
            if (element.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject) &&
                patternObject is TextPattern textPattern)
            {
                var text = textPattern.DocumentRange.GetText(-1);
                return NormalizeText(text);
            }
        }
        catch
        {
        }

        return SafeGet(() => element.Current.Name, string.Empty);
    }

    private static string GetValue(AutomationElement element)
    {
        try
        {
            if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var patternObject) &&
                patternObject is ValuePattern valuePattern)
            {
                return valuePattern.Current.Value ?? string.Empty;
            }
        }
        catch
        {
        }

        return string.Empty;
    }

    private static string GetBoundingRect(AutomationElement element)
    {
        var rect = SafeGet(() => element.Current.BoundingRectangle, Rect.Empty);
        if (rect.IsEmpty)
        {
            return string.Empty;
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"X={rect.X:0.##}, Y={rect.Y:0.##}, W={rect.Width:0.##}, H={rect.Height:0.##}");
    }

    private static string GetControlTypeName(AutomationElement element)
    {
        var controlType = SafeGet(() => element.Current.ControlType);
        var programmaticName = controlType?.ProgrammaticName;

        if (string.IsNullOrWhiteSpace(programmaticName))
        {
            return "Element";
        }

        var lastSeparatorIndex = programmaticName.LastIndexOf('.');
        return lastSeparatorIndex >= 0
            ? programmaticName[(lastSeparatorIndex + 1)..]
            : programmaticName;
    }

    private static AutomationElement? GetFirstChild(AutomationElement element)
    {
        try
        {
            return TreeWalker.ControlViewWalker.GetFirstChild(element);
        }
        catch
        {
            return null;
        }
    }

    private static AutomationElement? GetNextSibling(AutomationElement element)
    {
        try
        {
            return TreeWalker.ControlViewWalker.GetNextSibling(element);
        }
        catch
        {
            return null;
        }
    }

    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();
    }

    private static ScrollAmount ToAutomationScrollAmount(UiScrollAmount amount)
    {
        return amount switch
        {
            UiScrollAmount.LargeDecrement => ScrollAmount.LargeDecrement,
            UiScrollAmount.SmallDecrement => ScrollAmount.SmallDecrement,
            UiScrollAmount.NoAmount => ScrollAmount.NoAmount,
            UiScrollAmount.LargeIncrement => ScrollAmount.LargeIncrement,
            UiScrollAmount.SmallIncrement => ScrollAmount.SmallIncrement,
            _ => ScrollAmount.NoAmount
        };
    }

    private static T SafeGet<T>(Func<T> getter, T fallback = default!)
    {
        try
        {
            return getter();
        }
        catch (ElementNotAvailableException)
        {
            return fallback;
        }
        catch (InvalidOperationException)
        {
            return fallback;
        }
        catch (COMException)
        {
            return fallback;
        }
    }

    private sealed record XPathSegment(string ControlType, int Index);
}
