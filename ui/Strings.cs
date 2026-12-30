using System.Globalization;

namespace WinDV;

// Spec: docs/spec/localization.md
/// <summary>
/// Every piece of text the app shows, in English and Japanese. XAML reads it with
/// x:Bind, so it is checked at compile time and works under Native AOT. The
/// language is chosen once, before the window is built, by <see cref="Use"/>.
/// </summary>
public static class Strings
{
    /// <summary>The values of the language setting; anything else follows Windows.</summary>
    public const string EnglishChoice = "en";
    public const string JapaneseChoice = "ja";

    private static bool s_japanese;

    public static void Use(string choice) => s_japanese = choice switch
    {
        JapaneseChoice => true,
        EnglishChoice => false,
        _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja",
    };

    /// <summary>For XAML's Language property, which picks the right glyphs for kanji.</summary>
    public static string LanguageTag => s_japanese ? "ja-JP" : "en-US";

    private static string Pick(string english, string japanese) => s_japanese ? japanese : english;

    // ------------------------------------------------------------------ Main window

    public static string CaptureFromTape => Pick("Capture from tape", "テープから取り込み");
    public static string RecordToTape => Pick("Record to tape", "テープへ書き出し");
    public static string Settings => Pick("Settings", "設定");
    public static string AboutWinDV => Pick("About WinDV", "WinDV について");
    public static string Back => Pick("Back", "戻る");
    public static string NoPicture => Pick("No picture", "映像がありません");
    public static string Position => Pick("Position", "再生位置");
    public static string RecordedAtTip =>
        Pick("When this scene was recorded (from the tape)", "この場面を撮影した日時(テープの情報)");

    public static string Rewind => Pick("Rewind", "巻き戻し");
    public static string RewindTip => Pick("Rewind (Ctrl+Left)", "巻き戻し (Ctrl+←)");
    public static string Play => Pick("Play", "再生");
    public static string PlayTip => Pick("Play (Ctrl+Space)", "再生 (Ctrl+Space)");
    public static string Pause => Pick("Pause", "一時停止");
    public static string PauseTip => Pick("Pause (Ctrl+P)", "一時停止 (Ctrl+P)");
    public static string Stop => Pick("Stop", "停止");
    public static string StopTip => Pick("Stop (Esc)", "停止 (Esc)");
    public static string FastForward => Pick("Fast forward", "早送り");
    public static string FastForwardTip => Pick("Fast forward (Ctrl+Right)", "早送り (Ctrl+→)");

    public static string FromStart => Pick("From start", "先頭から取込");
    public static string FromStartTip =>
        Pick("Rewind the tape, then capture from the start", "テープを巻き戻して、先頭から取り込みます");
    public static string CaptureTip =>
        Pick("Start / stop capturing to disk (Ctrl+R)", "取り込みの開始・停止 (Ctrl+R)");
    public static string CaptureToDisk => Pick("Capture to disk", "ディスクに取り込む");
    public static string Rec => Pick("REC", "REC");
    public static string StopRec => Pick("Stop REC", "REC 停止");
    public static string RecordingToTape => Pick("Recording to tape", "テープに録画中");

    public static string Camcorder => Pick("Camcorder", "ビデオカメラ");
    public static string NoDvDevice => Pick("No DV device found", "DV 機器が見つかりません");
    public static string LookForDevices => Pick("Look for devices again", "機器をもう一度探す");
    public static string RefreshDevices => Pick("Refresh devices", "機器の一覧を更新");
    public static string SaveTo => Pick("Save to", "保存先");
    public static string SaveToPlaceholder => Pick(
        @"Folder and name, e.g. D:\Video\Holiday. Empty: your Videos folder, named by date",
        @"空欄なら「ビデオ」に日時の名前で保存。指定する場合の例: D:\Video\旅行");
    // Offered by Browse for "name the files by date"; see CapturePath.
    public static string DateName => Pick("(date)", "(日時)");
    public static string Browse => Pick("Browse...", "参照...");
    public static string AviFiles => Pick("AVI files", "AVI ファイル");
    public static string AviFilesPlaceholder => Pick(
        "Drop DV AVI files here, or browse (separate several with |)",
        "DV の AVI ファイルをドロップするか、参照で選択(複数は | で区切る)");

    public static string ViewOnGitHub => Pick("View on GitHub", "GitHub で見る");
    public static string Buffer => Pick("Buffer", "バッファー");
    public static string BufferTip => Pick(
        "Frames waiting between the source and the destination", "読み込み元と書き込み先の間で待っているコマ数");
    public static string DiskTip => Pick(
        "Free space where captures are saved, and roughly how much DV video fits. Capture stops by itself, " +
        "with the file saved, if the disk gets nearly full.",
        "保存先の空き容量と、入る DV 映像のおおよその長さ。空きがなくなりそうになると、ファイルを保存して取り込みを止めます。");
    public static string SignalTip => Pick(
        "Whether DV frames are arriving from the camcorder or files", "カメラやファイルから映像が届いているか");
    public static string File => Pick("File", "ファイル");
    public static string FileTip => Pick(
        "Frames written to the current file. It resets and a new file starts once it reaches the " +
        "\"Max frames per file\" setting.",
        "今のファイルに書き込んだコマ数。「1 ファイルの最大コマ数」に達すると、次のファイルに切り替わります。");
    public static string PreviewVolume => Pick("Preview volume", "プレビューの音量");
    public static string Mute => Pick("Mute", "ミュート");
    public static string Unmute => Pick("Unmute", "ミュート解除");

    // ------------------------------------------------------------------ Settings

    public static string On => Pick("On", "オン");
    public static string Off => Pick("Off", "オフ");
    public static string LetWinDvRunTape => Pick("Let WinDV run the tape", "テープの操作を WinDV に任せる");
    public static string DeckControlHelp => Pick(
        "REC starts the tape if it isn't playing, and Record to tape puts the camcorder into record by itself. " +
        "Turn this off to operate the camcorder by hand. The transport buttons work either way.",
        "REC を押すと、テープが再生中でなければ再生を始めます。テープへの書き出しでは、カメラを自動で録画状態にします。" +
        "カメラを手で操作する場合はオフにしてください。再生や停止のボタンは、どちらでも使えます。");
    public static string AviFormat => Pick("AVI format", "AVI の形式");
    public static string AviType1 => Pick(
        "Type 1: one interleaved DV stream (iavs)", "Type 1: 映像と音声がまとまった 1 本の DV ストリーム (iavs)");
    public static string AviType2 => Pick(
        "Type 2: separate video and audio streams (vids + auds). Most editors prefer this.",
        "Type 2: 映像と音声が別々のストリーム (vids + auds)。多くの編集ソフトに向いています。");
    public static string ChapterList => Pick("One file with a chapter list", "1 ファイルにまとめてチャプター一覧を作る");
    public static string ChapterListHelp => Pick(
        "Keeps each capture in one file and notes where the recording time jumps (by more than the seconds " +
        "below) in a .chapters.txt file next to it, for FFmpeg to add as chapters.",
        "1 回の取り込みを 1 つのファイルにして、撮影日時が飛んだ位置(下の秒数を超えた場合)を、" +
        "横の .chapters.txt に書き出します。FFmpeg でチャプターとして取り込めます。");
    public static string SplitFiles => Pick("Split files", "ファイルの分け方");
    public static string SplitByScene => Pick("At each scene (time jump or frame limit)", "場面ごと (日時の飛び・最大コマ数)");
    public static string SplitByDay => Pick("One file per recording day", "撮影日ごと");
    public static string RewindAfter => Pick("Rewind when the capture finishes", "取り込みが終わったら巻き戻す");
    public static string RewindAfterHelp => Pick(
        "When a capture ends by itself at the end of the tape, stops the tape and rewinds it. Needs \"Stop when " +
        "the signal ends\" or \"Skip blank parts\" to be on.",
        "テープの終わりで取り込みが自動的に終了したら、テープを停止して巻き戻します。「信号が終わったら停止する」か" +
        "「無録画部分を飛ばして取り込みを続ける」をオンにしてください。");
    public static string TimeJump => Pick("New file on a time jump of (s)", "区切りとみなす日時の飛び(秒)");
    public static string TimeJumpTip => Pick(
        "Start a new file when the camcorder's recording time jumps (a new scene). 0 turns this off.",
        "撮影日時が飛んだら(場面が変わったら)、ファイルを分けます。チャプター一覧を作る場合は、チャプターの区切りになります。0 で無効です。");
    public static string MaxFrames => Pick("Max frames per file", "1 ファイルの最大コマ数");
    public static string EveryNth => Pick("Keep every Nth frame", "N コマごとに 1 コマ残す");
    public static string EveryNthTip => Pick(
        "1 keeps every frame. Higher values make time-lapse captures.",
        "1 はすべてのコマを残します。大きくするとタイムラプスになります。");
    public static string StopOnSignalEnd => Pick("Stop when the signal ends", "信号が終わったら停止する");
    public static string AfterSeconds => Pick("after (seconds)", "停止までの秒数");
    public static string StopOnSignalHelp => Pick(
        "Finishes the capture on its own when no video has arrived, or the picture has stayed frozen, for this " +
        "long, for example at the end of the recorded part of a tape. Frozen frames are left out of the file. " +
        "If your tapes have blank gaps between recordings, use the option below instead.",
        "この秒数の間、映像が届かないか、画が止まったままのときは(録画の終わりなど)、取り込みを自動で終了します。" +
        "止まった画はファイルに含めません。録画の間に何も録画されていない部分があるテープでは、下の設定を使ってください。");
    public static string SkipBlank => Pick("Skip blank parts and keep capturing", "無録画部分を飛ばして取り込みを続ける");
    public static string SkipBlankHelp => Pick(
        "Leaves blank stretches of tape out of the file and carries on to the next recording. The capture " +
        "finishes after 5 minutes of blank tape.",
        "何も録画されていない部分をファイルから除き、次の録画まで取り込みを続けます。無録画が 5 分続くと終了します。");
    public static string DateFormat => Pick("Date and time in file names", "ファイル名に入れる日時");
    public static string NumberingDigits => Pick("Numbering digits", "連番の桁数");
    public static string ExampleFileName => Pick("Example file name", "ファイル名の例");
    public static string DateFormatHelp => Pick(
        "Uses strftime codes such as %Y year, %m month, %d day, %H hour, %M minute, %S second. The date comes " +
        "from the tape where available.",
        "%Y 年、%m 月、%d 日、%H 時、%M 分、%S 秒などの strftime 形式で指定します。日時は、テープにあればその値を使います。");
    public static string LeaderAvi => Pick("Leader AVI (recorded before the files)", "先頭に付ける AVI(ファイルの前に録画)");
    public static string LeaderPlaceholder => Pick("Optional, e.g. a few seconds of black", "省略可(例: 数秒の黒い画面)");
    public static string TrailerAvi => Pick("Trailer AVI (recorded after the files)", "末尾に付ける AVI(ファイルの後に録画)");
    public static string Optional => Pick("Optional", "省略可");
    public static string ShowWhileRecording => Pick("Show the picture while recording", "書き出し中も映像を表示する");

    // Shown in both languages, so it can be found by someone who can't read the current one.
    public static string Language => "Language / 言語";
    public static string LanguageAutomatic => Pick("Automatic (follow Windows)", "自動 (Windows に合わせる)");
    public static string LanguageHelp => Pick(
        "Takes effect the next time WinDV starts.", "次回の WinDV の起動から反映されます。");

    public static string Updates => Pick("Updates", "アップデート");
    public static string TellNewVersion => Pick("Tell me when a new version is out", "新しいバージョンが出たら知らせる");
    public static string CheckNow => Pick("Check Now", "今すぐ確認");
    public static string Checking => Pick("Checking…", "確認中…");
    public static string UpdateCheckHelp => Pick(
        "At most once a day, WinDV asks GitHub for the number of its latest version. Nothing about you or your " +
        "videos is sent, and nothing is downloaded or installed unless you click Update Now.",
        "1 日に 1 回まで、GitHub に最新バージョンの番号を問い合わせます。利用者や動画の情報は送りません。" +
        "「今すぐ更新」を押さない限り、ダウンロードもインストールもしません。");
    public static string Cancel => Pick("Cancel", "キャンセル");
    public static string Save => Pick("Save", "保存");
    public static string InvalidDateExample =>
        Pick("(the date format has an invalid % code)", "(日時の形式に使えない % 指定があります)");
    public static string InvalidDateFormat =>
        Pick("The date format has an invalid % code.", "日時の形式に使えない % 指定があります。");

    public static string FrameEstimate(string pal, string ntsc) => Pick(
        $"~{pal} at PAL (25 fps) · ~{ntsc} at NTSC (29.97 fps)",
        $"PAL (25 fps) で約 {pal} · NTSC (29.97 fps) で約 {ntsc}");

    public static string HoursMinutes(int hours, int minutes) =>
        Pick($"{hours}h {minutes}m", $"{hours} 時間 {minutes} 分");

    public static string MinutesSeconds(int minutes, int seconds) =>
        Pick($"{minutes}m {seconds}s", $"{minutes} 分 {seconds} 秒");

    // ------------------------------------------------------------------ Dialogs and files

    public static string CommandLineTitle => Pick("WinDV command line", "WinDV のコマンドライン");
    public static string Usage => Pick("Usage:", "使い方:");
    public static string Close => Pick("Close", "閉じる");
    public static string AviVideo => Pick("AVI video", "AVI ビデオ");
    public static string DropSaveHere => Pick("Save captures here", "ここに取り込みを保存");
    public static string AboutIntro => Pick(
        "Capture DV video from a camcorder over FireWire, and record it back to tape.",
        "FireWire でつないだビデオカメラから DV 映像を取り込み、テープに書き戻すこともできます。");

    public static string AboutVersion(string version, string bitness) => Pick(
        $"WinDV {version} ({bitness}) by yuki-untitled, 2026",
        $"WinDV {version} ({bitness}) 作者: yuki-untitled、2026 年");

    public static string AboutDerivative => Pick(
        "WinDV 3 is an unofficial derivative of WinDV 2 by Makoto, who neither made nor supports this version.",
        "WinDV 3 は、Makoto さんの WinDV 2 をもとにした非公式な派生版です。この版は Makoto さんが作ったものではなく、サポートもしていません。");

    public static string AboutThanks => Pick(
        "With thanks to Petr Mourek, who wrote the original WinDV (2002-2003) and generously shared its source. " +
        "His capture engine is still the heart of this version. ",
        "オリジナルの WinDV (2002-2003) を作り、ソースを快く公開してくれた Petr Mourek 氏に感謝します。" +
        "氏の取り込みエンジンは、今もこのバージョンの中心です。");
    public static string AboutTip => Pick(
        "Tip: put the camcorder in VCR (tape) mode. Only one program at a time can use it.",
        "ヒント: ビデオカメラは VTR(再生)モードにしてください。同時に使えるプログラムは 1 つだけです。");

    // ------------------------------------------------------------------ Status

    public static string Rewinding => Pick("Rewinding the tape to the start...", "テープを先頭まで巻き戻しています...");
    public static string LivePressRec => Pick("Live. Press REC to capture.", "ライブ表示中。REC で取り込みを開始します。");
    public static string SkippingBlank => Pick("Skipping a blank part of the tape...", "無録画部分を飛ばしています...");
    public static string CapturingToDisk => Pick("Capturing to disk", "ディスクに取り込み中");
    public static string ReadyToRecord =>
        Pick("Ready. Press Play to record to tape.", "準備完了。再生を押すとテープに書き出します。");
    public static string FinishedDuration => Pick("Finished: captured the requested length", "完了: 指定の長さを取り込みました");
    public static string FinishedEndOfFiles =>
        Pick("Finished: all files recorded to tape", "完了: すべてのファイルをテープに書き出しました");
    public static string FinishedSignalEnded => Pick("Finished: the signal ended", "完了: 信号が終わりました");
    public static string StoppedDiskFull => Pick("Stopped: the disk is almost full", "停止: ディスクの空きがほとんどありません");
    public static string FinishedFrozen => Pick("Finished: the picture froze", "完了: 画が止まりました");
    public static string Finished => Pick("Finished", "完了");
    public static string ChooseFilesToRecord => Pick(
        "Choose AVI files, then press Play to record them to tape.",
        "AVI ファイルを選んで再生を押すと、テープに書き出します。");
    public static string NotConnectedTurnOn => Pick(
        "Not connected. Turn the camcorder on in VTR (playback) mode.",
        "未接続。ビデオカメラを VTR(再生)モードで電源を入れてください。");
    public static string NotConnected => Pick("Not connected", "未接続");
    public static string Connecting => Pick("Connecting to the camcorder...", "ビデオカメラに接続しています...");

    public static string NoDeckControl => Pick("No deck control", "テープ操作不可");
    public static string DeckStopped => Pick("Stopped", "停止中");
    public static string DeckPlaying => Pick("Playing", "再生中");
    public static string DeckPaused => Pick("Paused", "一時停止中");
    public static string DeckCueForward => Pick("Cue forward", "早送りサーチ");
    public static string DeckCueReverse => Pick("Cue reverse", "巻き戻しサーチ");
    public static string DeckRecording => Pick("Recording", "録画中");
    public static string DeckRecordPause => Pick("Record pause", "録画一時停止");
    public static string Signal => Pick("Signal", "信号あり");
    public static string NoSignal => Pick("No signal", "信号なし");

    public static string Dropped(int frames) => Pick($"{frames} dropped", $"コマ落ち {frames}");

    public static string TimeLeft(string time) => Pick($"~{time} left", $"残り約 {time}");

    public static string DiskFree(string bytes, string duration) =>
        Pick($"{bytes} free, {duration} of DV", $"空き {bytes}、DV で{duration}");

    public static string AboutHours(double hours) => Pick($"about {hours:0} h", $"約 {hours:0} 時間");

    public static string AboutMinutes(double minutes) => Pick($"about {minutes:0} min", $"約 {minutes:0} 分");

    // ------------------------------------------------------------------ Messages

    public static string SomethingWentWrong => Pick("Something went wrong", "エラーが発生しました");
    public static string CaptureFinished => Pick("Capture finished", "取り込みが完了しました");
    public static string DiskFullTitle =>
        Pick("Capture stopped: the disk is almost full", "取り込み停止: ディスクの空きがほとんどありません");
    public static string DiskFullMessage => Pick(
        "The capture was stopped and the file saved before the disk filled up. Free up some space, or choose " +
        "another drive, then press REC to continue.",
        "ディスクがいっぱいになる前に取り込みを止め、ファイルを保存しました。空きを作るか別のドライブを選んで、" +
        "REC を押すと続けられます。");

    public static string NoVideoStopped(int seconds) => Pick(
        $"No video arrived for {seconds} seconds (end of the tape?), so the capture was stopped and the file saved.",
        $"映像が {seconds} 秒間届かなかったため(テープの終わり?)、取り込みを止めてファイルを保存しました。");

    public static string BlankTapeStopped => Pick(
        "The tape was blank for 5 minutes (end of the tape?), so the capture was stopped and the file saved.",
        "無録画が 5 分続いたため(テープの終わり?)、取り込みを止めてファイルを保存しました。");

    public static string FrozenStopped(int seconds) => Pick(
        $"The picture stayed frozen for {seconds} seconds (end of the tape?), so the capture was stopped and " +
        "the file saved without the frozen part.",
        $"画が {seconds} 秒間止まったままだったため(テープの終わり?)、取り込みを止め、止まった部分を除いて保存しました。");

    public static string DisconnectedTitle => Pick("The camcorder was disconnected", "ビデオカメラとの接続が切れました");
    public static string DisconnectedCapturing => Pick(
        "The capture was stopped and the file saved. Turn the camcorder back on and WinDV reconnects by " +
        "itself; then press REC to carry on.",
        "取り込みを止めて、ファイルを保存しました。ビデオカメラの電源を入れ直すと自動で再接続します。" +
        "REC を押すと続けられます。");
    public static string DisconnectedRecording => Pick(
        "Recording to tape was stopped. Turn the camcorder back on, then press Play to record again.",
        "テープへの書き出しを停止しました。ビデオカメラの電源を入れ直して、再生を押すともう一度書き出します。");
    public static string DisconnectedCapture => Pick(
        "Turn it back on and WinDV reconnects by itself.", "電源を入れ直すと、自動で再接続します。");
    public static string DisconnectedRecord =>
        Pick("Turn it back on before recording to tape.", "テープに書き出す前に、電源を入れ直してください。");

    public static string ChooseDevice => Pick("Choose a DV device first.", "先に DV 機器を選んでください。");
    public static string ChooseFiles =>
        Pick("Choose the AVI files to record first.", "先に書き出す AVI ファイルを選んでください。");
    public static string TapeDidNotStop => Pick(
        "The tape didn't stop, so the capture wasn't started.", "テープが停止しないため、取り込みを開始しませんでした。");
    public static string TapeDidNotRewind => Pick(
        "The tape didn't finish rewinding, so the capture wasn't started.",
        "テープの巻き戻しが終わらないため、取り込みを開始しませんでした。");
    public static string TapeNotRewound =>
        Pick("The tape didn't stop, so it wasn't rewound.", "テープが停止しないため、巻き戻しませんでした。");
    public static string EngineNotRunning => Pick("The DV engine is not running.", "DV エンジンが動いていません。");
    public static string EngineCannotStart => Pick("Can't start the DV engine.", "DV エンジンを起動できません。");

    public static string EngineError(string result) => Pick(
        $"The DV engine reported an error ({result}).", $"DV エンジンがエラーを返しました ({result})。");

    public static string CouldNotChooseFile(string reason) => Pick(
        $"Couldn't choose a capture file: {reason}", $"保存先のファイルを選べませんでした: {reason}");

    // ------------------------------------------------------------------ Updates

    public static string CouldNotReachGitHub => Pick(
        "Couldn't reach GitHub. Try again later.", "GitHub に接続できません。後でもう一度試してください。");
    public static string UpToDate => Pick("You're up to date.", "最新の状態です。");
    public static string NoMatchingUpdate => Pick(
        "Couldn't find a matching update to download. Use the link below instead.",
        "ダウンロードできる更新が見つかりません。下のリンクから入手してください。");
    public static string UpdateFailed => Pick(
        "Couldn't download or run the update. Use the link below instead.",
        "更新のダウンロードまたは実行に失敗しました。下のリンクから入手してください。");
    public static string Downloading => Pick("Downloading…", "ダウンロード中…");
    public static string DownloadingUpdate => Pick("Downloading the update…", "更新をダウンロードしています…");
    public static string UpdateNow => Pick("Update Now", "今すぐ更新");
    public static string CanInstallUpdate => Pick(
        "WinDV can download and install it for you, or get it from the release page yourself.",
        "WinDV がダウンロードしてインストールします。リリースページから自分で入手することもできます。");
    public static string GetFromReleasePage => Pick(
        "Get it from the release page. Your settings carry over.", "リリースページから入手してください。設定は引き継がれます。");

    public static string UpdateAvailable(string? version) => Pick(
        $"WinDV {version} is available", $"WinDV {version} が公開されています");

    public static string UpdateAvailableStatus(string? version) => Pick(
        $"WinDV {version} is available.", $"WinDV {version} が公開されています。");
}
