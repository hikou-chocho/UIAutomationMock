using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using UiAutomation.Core;
using UiAutomation.Core.Models;

namespace UiAutomation.MockApp;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly IUiAutomationService _service = new UiAutomationService();
    private UiWindowInfo? _selectedWindow;
    private UiNode? _selectedNode;
    private string _statusMessage = "Ready.";

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
    }

    public ObservableCollection<UiWindowInfo> Windows { get; } = [];

    public ObservableCollection<UiNode> TreeRoots { get; } = [];

    public UiWindowInfo? SelectedWindow
    {
        get => _selectedWindow;
        set
        {
            if (!SetProperty(ref _selectedWindow, value))
            {
                return;
            }

            SelectedNode = null;
            TreeRoots.Clear();

            if (value is not null)
            {
                StatusMessage = $"Selected window: {value}";
            }
        }
    }

    public UiNode? SelectedNode
    {
        get => _selectedNode;
        set => SetProperty(ref _selectedNode, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        RefreshWindows();
    }

    private void RefreshWindowsButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshWindows();
    }

    private void LoadTreeButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedWindow is null || SelectedWindow.Hwnd == IntPtr.Zero)
        {
            StatusMessage = "Select a window first.";
            return;
        }

        try
        {
            var root = _service.GetWindowTree(SelectedWindow.Hwnd);
            TreeRoots.Clear();
            TreeRoots.Add(root);
            SelectedNode = root;
            StatusMessage = $"Tree loaded for HWND 0x{SelectedWindow.Hwnd.ToInt64():X}.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to load tree: {ex.Message}";
        }
    }

    private void InvokeButton_Click(object sender, RoutedEventArgs e)
    {
        ExecuteAction(elementRef => _service.InvokeAction(elementRef));
    }

    private void SelectButton_Click(object sender, RoutedEventArgs e)
    {
        ExecuteAction(elementRef => _service.SelectionItemAction(elementRef, SelectionItemCommand.Select));
    }

    private void ScrollDownButton_Click(object sender, RoutedEventArgs e)
    {
        ExecuteAction(elementRef => _service.ScrollAction(
            elementRef,
            new ScrollRequest
            {
                VerticalAmount = UiScrollAmount.SmallIncrement,
                HorizontalAmount = UiScrollAmount.NoAmount
            }));
    }

    private void ScrollUpButton_Click(object sender, RoutedEventArgs e)
    {
        ExecuteAction(elementRef => _service.ScrollAction(
            elementRef,
            new ScrollRequest
            {
                VerticalAmount = UiScrollAmount.SmallDecrement,
                HorizontalAmount = UiScrollAmount.NoAmount
            }));
    }

    private void WindowsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SelectedWindow is null)
        {
            StatusMessage = "No window selected.";
        }
    }

    private void TreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        SelectedNode = e.NewValue as UiNode;
    }

    private void RefreshWindows()
    {
        Windows.Clear();

        foreach (var window in _service.GetTopLevelWindows())
        {
            Windows.Add(window);
        }

        if (Windows.Count == 0)
        {
            SelectedWindow = null;
            StatusMessage = "No top level windows were found.";
            return;
        }

        SelectedWindow = Windows.FirstOrDefault(window => window.Hwnd != IntPtr.Zero) ?? Windows[0];
        StatusMessage = $"{Windows.Count} windows loaded.";
    }

    private void ExecuteAction(Func<UiElementRef, UiActionResult> action)
    {
        var elementRef = CreateSelectedElementRef();
        if (elementRef is null)
        {
            return;
        }

        var result = action(elementRef);
        StatusMessage = result.Message;
    }

    private UiElementRef? CreateSelectedElementRef()
    {
        if (SelectedWindow is null || SelectedWindow.Hwnd == IntPtr.Zero)
        {
            StatusMessage = "Select a valid window first.";
            return null;
        }

        if (SelectedNode is null)
        {
            StatusMessage = "Select a node first.";
            return null;
        }

        return new UiElementRef
        {
            WindowHandle = SelectedWindow.Hwnd,
            NodeId = SelectedNode.NodeId,
            XPath = SelectedNode.XPath,
            Name = SelectedNode.Name,
            AutomationId = SelectedNode.AutomationId,
            ControlType = SelectedNode.ControlType
        };
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
