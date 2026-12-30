using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDV.Services;

namespace WinDV.ViewModels;

// Spec: docs/spec/refactoring.md
public sealed partial class MainViewModel
{
    /// <summary>A newer WinDV is out: "WinDV 2.2.3 is available".</summary>
    [ObservableProperty] public partial string UpdateTitle { get; set; }
    [ObservableProperty] public partial Uri UpdateUri { get; set; }
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand))]
    public partial bool HasUpdate { get; set; }

    /// <summary>Result text for the Settings page's "Check Now" button.</summary>
    [ObservableProperty] public partial string UpdateCheckStatus { get; set; }

    /// <summary>Whether "Update Now" can offer to download and run the installer itself
    /// (the portable zip has nothing to run it on top of).</summary>
    public bool IsInstalledCopy { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand))]
    public partial bool IsUpdating { get; set; }
    [ObservableProperty] public partial string UpdateInstallError { get; set; } = "";

    private const long UpdateCheckIntervalSeconds = 24 * 60 * 60;

    /// <summary>
    /// Shows a notice when GitHub has a newer release. The last answer is kept, so
    /// a known update shows straight away; GitHub itself is asked at most once a day,
    /// unless <paramref name="force"/> skips both that throttle and the enabled setting
    /// (the Settings page's "Check Now" button), in which case <see cref="UpdateCheckStatus"/>
    /// is also filled in with the outcome.
    /// </summary>
    public async Task CheckForUpdatesAsync(bool force = false)
    {
        if (!force && !_settings.CheckForUpdates)
        {
            return;
        }

        ShowKnownUpdate();

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (!force && now - _settings.LastUpdateCheck is >= 0 and < UpdateCheckIntervalSeconds)
        {
            return;
        }

        UpdateCheckResult result = await UpdateChecker.GetLatestReleaseAsync();
        if (result.Outcome == UpdateCheckOutcome.CheckFailed)
        {
            if (force)
            {
                UpdateCheckStatus = "Couldn't reach GitHub. Try again later.";
            }

            return; // no answer: ask again next time
        }

        _settings.LastUpdateCheck = now;
        _settings.LatestRelease = result.Tag ?? "";
        if (force)
        {
            UpdateCheckStatus = result.Outcome == UpdateCheckOutcome.Available
                ? $"WinDV {UpdateChecker.NewerThanCurrent(result.Tag)?.ToString(3)} is available."
                : "You're up to date.";
        }

        ShowKnownUpdate();
    }

    /// <summary>The notice was closed: don't mention this release again.</summary>
    public void DismissUpdate()
    {
        HasUpdate = false;
        _settings.DismissedRelease = _settings.LatestRelease;
    }

    [RelayCommand(CanExecute = nameof(CanInstallUpdate))]
    private async Task InstallUpdateAsync()
    {
        IsUpdating = true;
        UpdateInstallError = "";
        string? installerPath = null;
        try
        {
            UpdateCheckResult result = await UpdateChecker.GetLatestReleaseAsync();
            UpdateAsset? asset = result.Tag is not null
                ? UpdateChecker.FindInstallerAsset(result.Assets, result.Tag)
                : null;
            if (result.Outcome != UpdateCheckOutcome.Available || asset is null)
            {
                UpdateInstallError = "Couldn't find a matching update to download. Use the link below instead.";
                return;
            }

            installerPath = await UpdateInstaller.DownloadAsync(asset.Url);
            UpdateInstaller.LaunchInstaller(installerPath);
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) // ERROR_CANCELLED (user clicked "No" on UAC)
        {
            UpdateInstaller.TryDeleteFile(installerPath);
            // The user intentionally cancelled elevation; don't report an error.
        }
        catch (Exception e) when (e is HttpRequestException or IOException or Win32Exception or ArgumentException
                                      or OperationCanceledException)
        {
            UpdateInstaller.TryDeleteFile(installerPath);
            UpdateInstallError = "Couldn't download or run the update. Use the link below instead.";
        }
        finally
        {
            IsUpdating = false;
        }
    }

    private bool CanInstallUpdate() => HasUpdate && IsInstalledCopy && !IsUpdating;

    private void ShowKnownUpdate()
    {
        string tag = _settings.LatestRelease;
        if (!_settings.CheckForUpdates || tag == _settings.DismissedRelease ||
            UpdateChecker.NewerThanCurrent(tag) is not Version newer)
        {
            return;
        }

        UpdateTitle = $"WinDV {newer.ToString(3)} is available";
        UpdateUri = UpdateChecker.ReleasePage(tag);
        HasUpdate = true;
    }
}
