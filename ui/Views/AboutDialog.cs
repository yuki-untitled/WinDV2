using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace WinDV.Views;

internal static class AboutDialog
{
    public const string ProjectUrl = "https://github.com/yuki-untitled/WinDV3";
    private const string UpstreamUrl = "https://github.com/mak0t0san/WinDV2";
    private const string OriginalUrl = "http://windv.mourek.cz/";

    public static ContentDialog Create()
    {
        var text = new RichTextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

        var intro = new Paragraph();
        intro.Inlines.Add(new Run { Text = Strings.AboutIntro });
        text.Blocks.Add(intro);

        var version = new Paragraph { Margin = new Thickness(0, 12, 0, 0) };
        version.Inlines.Add(new Run
        {
            Text = Strings.AboutVersion($"{typeof(AboutDialog).Assembly.GetName().Version?.ToString(3)}",
                Environment.Is64BitProcess ? "64-bit" : "32-bit"),
        });
        version.Inlines.Add(new LineBreak());
        version.Inlines.Add(Link(ProjectUrl, "github.com/yuki-untitled/WinDV3"));
        text.Blocks.Add(version);

        // Spec: docs/spec/release-3.0.md
        var upstream = new Paragraph { Margin = new Thickness(0, 12, 0, 0) };
        upstream.Inlines.Add(new Run { Text = Strings.AboutDerivative });
        upstream.Inlines.Add(new LineBreak());
        upstream.Inlines.Add(Link(UpstreamUrl, "github.com/mak0t0san/WinDV2"));
        text.Blocks.Add(upstream);

        var thanks = new Paragraph { Margin = new Thickness(0, 12, 0, 0) };
        thanks.Inlines.Add(new Run
        {
            Text = Strings.AboutThanks,
        });
        thanks.Inlines.Add(Link(OriginalUrl, "windv.mourek.cz"));
        text.Blocks.Add(thanks);

        var tips = new Paragraph { Margin = new Thickness(0, 12, 0, 0) };
        tips.Inlines.Add(new Run
        {
            Text = Strings.AboutTip,
        });
        text.Blocks.Add(tips);

        return new ContentDialog
        {
            Title = Strings.AboutWinDV,
            Content = text,
            CloseButtonText = Strings.Close,
            DefaultButton = ContentDialogButton.Close,
        };
    }

    private static Hyperlink Link(string url, string label)
    {
        var link = new Hyperlink { NavigateUri = new Uri(url) };
        link.Inlines.Add(new Run { Text = label });
        return link;
    }
}
