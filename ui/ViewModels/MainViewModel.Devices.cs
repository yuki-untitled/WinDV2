using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using WinDV.Interop;
using Microsoft.UI.Xaml.Controls;

namespace WinDV.ViewModels;

// Spec: docs/spec/refactoring.md
public sealed partial class MainViewModel
{
    // A camcorder arrives as several device interfaces, and the driver needs a
    // moment before the graph can be built.
    private static readonly TimeSpan DeviceSettleTime = TimeSpan.FromSeconds(1.5);

    public ObservableCollection<string> Devices { get; } = [];

    [RelayCommand]
    public async Task RefreshDevicesAsync()
    {
        if (_engine is null)
        {
            return;
        }

        string[] devices;
        try
        {
            devices = await _engine.ListDevicesAsync();
        }
        catch (EngineException e)
        {
            ShowError(e.Message);
            return;
        }

        string capture = CaptureDevice, record = RecordDevice;
        _presentDevices.Clear();
        _presentDevices.UnionWith(devices);
        Devices.Clear();
        foreach (string device in devices)
        {
            Devices.Add(device);
        }

        // Keep the saved choices selectable even while the device is unplugged.
        foreach (string saved in new[] { capture, record })
        {
            if (saved.Length > 0 && !Devices.Contains(saved))
            {
                Devices.Add(saved);
            }
        }
        CaptureDevice = capture;
        RecordDevice = record;
        // The values may be unchanged, but the lists they select from are new.
        OnPropertyChanged(nameof(CaptureDevice));
        OnPropertyChanged(nameof(RecordDevice));
    }

    private void RestartDeviceTimer()
    {
        _deviceTimer.Stop();
        _deviceTimer.Start();
    }

    // A capture device arrived or went away (settled by _deviceTimer): connect
    // when the chosen camcorder appears, and let go of it when it disappears.
    private async Task OnDevicesChangedAsync()
    {
        if (_engine is null)
        {
            return;
        }

        if (IsBusy)
        {
            RestartDeviceTimer(); // look again once the current action is done
            return;
        }
        await RefreshDevicesAsync();

        string device = IsCaptureTool ? CaptureDevice : RecordDevice;
        if (device.Length == 0)
        {
            return;
        }

        bool present = _presentDevices.Contains(device);
        EngineState state = Engine.GetStatus().State;
        if (present && state == EngineState.Idle && IsCaptureTool)
        {
            await RunAsync(InitPipelineAsync, resetOnError: false);
        }
        else if (!present && state != EngineState.Idle)
        {
            await DisconnectAsync(state);
        }
    }

    // The device in use has gone (turned off or unplugged): stop what was
    // running, keeping what was captured so far, and wait for it to come back.
    private async Task DisconnectAsync(EngineState state)
    {
        CancelCue();
        await RunAsync(async () =>
        {
            if (state == EngineState.Capturing)
            {
                await Engine.CaptureStopAsync();
            }

            await Engine.ResetAsync();
            _waitingForDevice = IsCaptureTool;
        });
        if (HasError)
        {
            return; // stopping failed: that message says more
        }

        string message = state switch
        {
            EngineState.Capturing => "The capture was stopped and the file saved. Turn the camcorder back on " +
                                     "and WinDV reconnects by itself; then press REC to carry on.",
            EngineState.Recording => "Recording to tape was stopped. Turn the camcorder back on, then press Play " +
                                     "to record again.",
            _ when IsCaptureTool => "Turn it back on and WinDV reconnects by itself.",
            _ => "Turn it back on before recording to tape.",
        };
        bool interrupted = state is EngineState.Capturing or EngineState.Recording;
        ShowMessage("The camcorder was disconnected", message,
            interrupted ? InfoBarSeverity.Warning : InfoBarSeverity.Informational);
    }
}
