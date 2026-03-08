namespace UiAutomation.Core.Models;

public sealed class UiWindowInfo
{
    public IntPtr Hwnd { get; init; }
    public string Title { get; init; } = string.Empty;
    public string ClassName { get; init; } = string.Empty;
    public int ProcessId { get; init; }

    public override string ToString()
    {
        var title = string.IsNullOrWhiteSpace(Title) ? "(No Title)" : Title;
        return $"{title} [{ClassName}] PID:{ProcessId} HWND:0x{Hwnd.ToInt64():X}";
    }
}
