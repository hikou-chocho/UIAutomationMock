namespace UiAutomation.Core.Models;

public sealed class UiActionResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;

    public static UiActionResult Ok(string message) => new()
    {
        Success = true,
        Message = message
    };

    public static UiActionResult Fail(string message) => new()
    {
        Success = false,
        Message = message
    };
}
