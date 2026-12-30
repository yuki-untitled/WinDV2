using System.ComponentModel;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WinDV.ViewModels;
using WinRT.Interop;

namespace WinDV;

// Spec: docs/spec/refactoring.md
public sealed partial class MainWindow
{
    private void SetMinimumWindowSize()
    {
        double scale = GetDpiForWindowScale();
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(MinWidth * scale);
            presenter.PreferredMinimumHeight = (int)(MinHeight * scale);
        }
    }

    // Called from Root_Loaded, once the window is actually shown on its starting monitor: moving
    // or resizing it earlier, before it has settled there, lets Windows silently rescale the
    // requested size by the DPI ratio between that monitor and the target one on a multi-monitor
    // setup where they're scaled differently, growing (or shrinking) the window a bit more every
    // time it's restored onto a monitor with different scaling.
    private void RestoreWindowPlacement()
    {
        double scale = GetDpiForWindowScale();
        int minW = (int)(MinWidth * scale), minH = (int)(MinHeight * scale);

        // The original WinDV's window was much smaller; grow old sizes to fit.
        int width = Math.Max(_settings.WindowWidth, minW);
        int height = Math.Max(_settings.WindowHeight, minH);
        if (_settings.IsFirstRun)
        {
            AppWindow.Resize(new SizeInt32((int)(1040 * scale), (int)(780 * scale)));
            return;
        }

        var rect = new RectInt32(_settings.WindowX, _settings.WindowY, width, height);
        // Picked from the saved top-left point, not the (possibly oversized) rect: on multi-monitor
        // setups, using the full rect could pick a neighboring monitor if the saved size happened to
        // overlap it more, snapping the window to fill the wrong monitor instead of keeping its size.
        DisplayArea area = DisplayArea.GetFromPoint(new PointInt32(_settings.WindowX, _settings.WindowY),
            DisplayAreaFallback.Nearest);
        RectInt32 work = area.WorkArea;
        rect.Width = Math.Min(rect.Width, work.Width);
        rect.Height = Math.Min(rect.Height, work.Height);
        rect.X = Math.Clamp(rect.X, work.X, work.X + work.Width - rect.Width);
        rect.Y = Math.Clamp(rect.Y, work.Y, work.Y + work.Height - rect.Height);

        // Move and resize separately: a single MoveAndResize that crosses into a differently-scaled
        // monitor gets its size rescaled by Windows too; a resize with no monitor change afterward isn't.
        AppWindow.Move(new PointInt32(rect.X, rect.Y));
        AppWindow.Resize(new SizeInt32(rect.Width, rect.Height));
    }

    private void SaveWindowPlacement()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: not OverlappedPresenterState.Restored })
        {
            return; // keep the last normal placement
        }

        _settings.WindowX = AppWindow.Position.X;
        _settings.WindowY = AppWindow.Position.Y;
        _settings.WindowWidth = AppWindow.Size.Width;
        _settings.WindowHeight = AppWindow.Size.Height;
    }

    private double GetDpiForWindowScale()
    {
        nint hwnd = WindowNative.GetWindowHandle(this);
        return Win32.GetDpiForWindow(hwnd) / 96.0;
    }

    // ------------------------------------------------------------------ Preview placement

    private void PreviewHost_SizeChanged(object sender, SizeChangedEventArgs e) => UpdatePreview();

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.HasPicture) or nameof(MainViewModel.SelectedTool))
        {
            UpdatePreview();
        }
    }

    // The preview is a native child window, so it is positioned by hand over
    // PreviewHost and hidden whenever XAML needs to draw in that area.
    private void UpdatePreview()
    {
        if (Root.XamlRoot is null || IsSettingsVisible || _modalCount > 0 || !ViewModel.HasPicture ||
            PreviewHost.ActualWidth < 1 || PreviewHost.ActualHeight < 1)
        {
            _engine.HidePreview();
            return;
        }

        double scale = Root.XamlRoot.RasterizationScale;
        var origin = PreviewHost.TransformToVisual(Root).TransformPoint(new Windows.Foundation.Point(0, 0));
        // Inset by the corner radius so the square window doesn't poke out.
        const double Inset = 2;
        int x = (int)Math.Round((origin.X + Inset) * scale);
        int y = (int)Math.Round((origin.Y + Inset) * scale);
        int w = (int)Math.Round((PreviewHost.ActualWidth - 2 * Inset) * scale);
        int h = (int)Math.Round((PreviewHost.ActualHeight - 2 * Inset) * scale);
        _engine.MovePreview(x, y, w, h);
    }
}
