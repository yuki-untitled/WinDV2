using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinDV.Interop;
using WinDV.Services;
using WinRT.Interop;

namespace WinDV;

// Spec: docs/spec/refactoring.md
public sealed partial class MainWindow
{
    // Spec: docs/spec/bugs/17_browse-button.md
    private async void BrowseCapture_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.VideosLibrary };
            // Keep the explicit List<string>: with a collection expression the Native AOT
            // build throws here (https://github.com/microsoft/CsWinRT/issues/1998).
            picker.FileTypeChoices.Add(Strings.AviVideo, new List<string> { ".avi" });
            string name = Path.GetFileName(CapturePath.BaseFor(ViewModel.CaptureFile));
            picker.SuggestedFileName = name.Length > 0 ? name : "capture";
            InitializeWithWindow.Initialize(picker, _hwnd);

            StorageFile? file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                return;
            }

            // The picker creates an empty placeholder file; captures get their own names.
            await DeletePlaceholderAsync(file);
            TrySetWorkingDirectory(Path.GetDirectoryName(file.Path) ?? ".");
            ViewModel.CaptureFile = DvEngine.CaptureBase(file.Path);
        }
        catch (Exception ex)
        {
            // Nothing may escape an async void handler, and a silent failure can't be reported.
            ViewModel.ReportBrowseFailure(ex.Message);
        }
    }

    private static async Task DeletePlaceholderAsync(StorageFile file)
    {
        try
        {
            var properties = await file.GetBasicPropertiesAsync();
            if (properties.Size == 0)
            {
                await file.DeleteAsync();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private async void BrowseRecord_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.VideosLibrary };
        picker.FileTypeFilter.Add(".avi");
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, _hwnd);

        IReadOnlyList<StorageFile> files = await picker.PickMultipleFilesAsync();
        if (files.Count == 0)
        {
            return;
        }

        TrySetWorkingDirectory(Path.GetDirectoryName(files[0].Path) ?? ".");
        ViewModel.RecordFiles = string.Join(" | ", files.Select(f => f.Path));
    }

    private void Files_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Link;
            e.DragUIOverride.Caption = ViewModel.IsCaptureTool ? Strings.DropSaveHere : Strings.RecordToTape;
        }
    }

    private async void Files_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        var paths = (await e.DataView.GetStorageItemsAsync()).Select(i => i.Path).Where(p => p.Length > 0).ToList();
        if (paths.Count == 0)
        {
            return;
        }

        if (ViewModel.IsCaptureTool)
        {
            string path = paths[0];
            // A dropped folder means "capture into this folder", named by date.
            ViewModel.CaptureFile = Directory.Exists(path)
                ? CapturePath.BaseFor(path)
                : DvEngine.CaptureBase(path);
        }
        else
        {
            ViewModel.RecordFiles = string.Join(" | ", paths);
        }
    }
}
