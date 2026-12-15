using ClimateColumn.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClimateColumn.Tests;

/// <summary>
/// Where a program finds its HITRAN line lists: the repository's data/ when it runs inside the
/// repository, else data/ beside the program, which is where the installer downloads them.
/// Built on temporary folders, so these need no real data and run in CI.
/// </summary>
[TestClass]
public class LineListLocationTests
{
    private const string File_ = HitranLineList.Co2FifteenMicron;

    private string _root = null!;

    [TestInitialize]
    public void CreateRoot()
    {
        _root = Path.Combine(Path.GetTempPath(), "climatecolumn-locate-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void RemoveRoot() => Directory.Delete(_root, recursive: true);

    private string Touch(params string[] parts)
    {
        string path = Path.Combine(new[] { _root }.Concat(parts).ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
        return path;
    }

    [TestMethod]
    public void AnInstalledProgramFindsTheListsBesideItself()
    {
        // An installed program: no solution anywhere above it.
        string expected = Touch("ClimateColumn", "data", File_);

        Assert.AreEqual(expected, HitranLineList.Locate(File_, Path.Combine(_root, "ClimateColumn")));
    }

    [TestMethod]
    public void InsideTheRepositoryTheRepositorysDataWins()
    {
        Touch("ClimateColumn.sln");
        string repository = Touch("data", File_);
        Touch("bin", "data", File_); // a stray copy beside the binaries must not take over

        Assert.AreEqual(repository, HitranLineList.Locate(File_, Path.Combine(_root, "bin")));
    }

    [TestMethod]
    public void InsideARepositoryWithoutDataTheProgramsOwnCopyIsUsed()
    {
        Touch("ClimateColumn.sln");
        string beside = Touch("bin", "data", File_);

        Assert.AreEqual(beside, HitranLineList.Locate(File_, Path.Combine(_root, "bin")));
    }

    [TestMethod]
    public void NothingFetchedMeansNull()
    {
        Directory.CreateDirectory(Path.Combine(_root, "bin"));

        Assert.IsNull(HitranLineList.Locate(File_, Path.Combine(_root, "bin")));
    }
}
