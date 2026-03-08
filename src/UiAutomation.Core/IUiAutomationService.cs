using UiAutomation.Core.Models;

namespace UiAutomation.Core;

public interface IUiAutomationService
{
    IReadOnlyList<UiWindowInfo> GetTopLevelWindows();
    UiNode GetWindowTree(IntPtr hwnd);
    UiActionResult InvokeAction(UiElementRef elementRef);
    UiActionResult SelectionItemAction(UiElementRef elementRef, SelectionItemCommand command);
    UiActionResult ScrollAction(UiElementRef elementRef, ScrollRequest request);
}
