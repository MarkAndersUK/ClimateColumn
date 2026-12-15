using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClimateColumn.Charts.Tests;

/// <summary>
/// Covers the help file F1 opens: docs/user-guide.md, embedded in the exe and rendered to HTML.
/// None of these need HITRAN data, so they run in CI too.
/// </summary>
[TestClass]
public class HelpPageTests
{
    private static string Guide() => HelpPage.Markdown();

    [TestMethod]
    public void TheGuideIsEmbeddedAndMatchesTheRepositoryCopy()
    {
        // The embedded copy is what users see; the repository copy is what gets edited. They
        // must be the same file, or F1 shows a stale guide.
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "ClimateColumn.sln"))) root = Path.GetDirectoryName(root)!;
        string onDisk = File.ReadAllText(Path.Combine(root, "docs", "user-guide.md"));

        Assert.AreEqual(onDisk.Replace("\r\n", "\n"), Guide().Replace("\r\n", "\n"));
    }

    [TestMethod]
    public void EveryInPageLinkLandsOnAHeading()
    {
        string html = HelpPage.ToHtml(Guide(), dark: true);
        var ids = Regex.Matches(html, "id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        var targets = Regex.Matches(html, "href=\"#([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();

        Assert.IsTrue(targets.Count >= 11, "the contents list alone has 11 links");
        foreach (var target in targets)
        {
            Assert.IsTrue(ids.Contains(target), $"#{target} has no heading to land on");
        }
    }

    [TestMethod]
    public void HeadingIdsFollowGitHubsRule()
    {
        // The guide's links were written for GitHub, so its slugs have to match GitHub's.
        Assert.AreEqual("23-standalone-programs", HelpPage.Slug("2.3 Standalone programs"));
        Assert.AreEqual("9-the-charts-app", HelpPage.Slug("9. The charts app"));
        Assert.AreEqual("convection-and-surface-fluxes", HelpPage.Slug("Convection and surface fluxes"));
        Assert.AreEqual("greenhouse-gases-grey-model", HelpPage.Slug("Greenhouse gases (grey model)"));
    }

    [TestMethod]
    public void RendersEveryKindOfBlockTheGuideUses()
    {
        string html = HelpPage.ToHtml(Guide(), dark: false);

        StringAssert.Contains(html, "<title>ClimateColumn user guide</title>");
        StringAssert.Contains(html, "<table>");
        StringAssert.Contains(html, "<pre><code>");
        StringAssert.Contains(html, "<blockquote>");
        StringAssert.Contains(html, "<ul>");
        StringAssert.Contains(html, "<strong>");
        StringAssert.Contains(html, "<code>--spectral</code>");

        // No Markdown syntax should survive into the page as literal text.
        string text = Regex.Replace(html, "<pre>.*?</pre>|<code>.*?</code>|<style>.*?</style>", "",
            RegexOptions.Singleline);
        Assert.IsFalse(text.Contains("**"), "unconverted bold");
        Assert.IsFalse(Regex.IsMatch(text, @"\]\("), "unconverted link");
        Assert.IsFalse(Regex.IsMatch(text, "^#", RegexOptions.Multiline), "unconverted heading");
    }

    [TestMethod]
    public void CodeIsShownLiterally()
    {
        string html = HelpPage.ToHtml("Use `--a *b* [c](d) <e>` here.", dark: false);

        StringAssert.Contains(html, "<code>--a *b* [c](d) &lt;e&gt;</code>");
    }

    [TestMethod]
    public void LinksToOtherRepositoryFilesGoToGitHub()
    {
        // The page is written to the temp folder, where a relative link would lead nowhere.
        string html = HelpPage.ToHtml("See the [README](../README.md) and [this](#here).", dark: false);

        StringAssert.Contains(html,
            "href=\"https://github.com/MarkAndersUK/ClimateColumn/blob/main/README.md\"");
        StringAssert.Contains(html, "href=\"#here\"");
    }

    [TestMethod]
    public void TheAboutBoxBuildsInBothThemes()
    {
        foreach (bool dark in new[] { false, true })
        {
            using var about = new AboutForm(dark ? ChartTheme.Dark : ChartTheme.Light, dark);
            about.CreateControl();
            Assert.AreEqual("About ClimateColumn", about.Text);
        }
    }
}
