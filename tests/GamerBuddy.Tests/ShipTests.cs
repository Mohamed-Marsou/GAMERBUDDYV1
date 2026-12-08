using GamerBuddy.Core;
using Xunit;

namespace GamerBuddy.Tests;

public class ShipTests
{
    private static ExeFile Exe(string name, long size = 1000, string product = "") => new(@"D:\Games\X\" + name, size, product);

    private static string Best(string folder, params ExeFile[] files) => Path.GetFileName(ExePicker.Rank(folder, files).First().Path);

    [Fact]
    public void Folder_pick_prefers_the_name_over_the_size()
    {
        Assert.Equal("FC25.exe", Best("EA SPORTS FC 25", Exe("FC25.exe", 400), Exe("FC25_Trial.exe", 500), Exe("EAAntiCheat.GameServiceLauncher.exe", 900)));
        Assert.Equal("RDR2.exe", Best("Red Dead Redemption 2", Exe("RDR2.exe", 900), Exe("PlayRDR2.exe", 950)));
        Assert.Equal("Cyberpunk2077.exe", Best("Cyberpunk 2077", Exe("REDprelauncher.exe", 800), Exe("Cyberpunk2077.exe", 300)));
    }

    [Fact]
    public void Folder_pick_skips_installers_and_helpers()
    {
        var found = ExePicker.Rank("Some Game", [Exe("unins000.exe", 9000), Exe("UnityCrashHandler64.exe"), Exe("vc_redist.x64.exe"), Exe("Setup.exe"), Exe("sg.exe")]);
        Assert.Equal(["sg.exe"], found.Select(f => Path.GetFileName(f.Path)));
        Assert.Empty(ExePicker.Rank("Some Game", [Exe("unins000.exe")]));
    }

    [Fact]
    public void Folder_pick_uses_the_product_name_then_the_size()
    {
        Assert.Equal("b.exe", Best("Iron Vale", Exe("a.exe", 5000), Exe("b.exe", 1000, "Iron Vale")));
        Assert.Equal("a.exe", Best("Iron Vale", Exe("a.exe", 5000), Exe("b.exe", 1000)));
    }

    [Fact]
    public void Folder_pick_reads_only_the_folder_itself()
    {
        var folder = Directory.CreateTempSubdirectory("gb-pick-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "deeper"));
            File.WriteAllText(Path.Combine(folder, "deeper", "game.exe"), "x");
            Assert.Empty(ExePicker.Read(folder));
            File.WriteAllText(Path.Combine(folder, "top.exe"), "x");
            Assert.Single(ExePicker.Read(folder));
        }
        finally { Directory.Delete(folder, true); }
    }

    private static string Release(string tag, string page = "https://github.com/" + Updates.Repository + "/releases/tag/x") =>
        $$"""{"tag_name":"{{tag}}","html_url":"{{page}}"}""";

    [Fact]
    public void Updates_only_offer_newer_versions_from_our_own_page()
    {
        Assert.Equal("0.2.0", Updates.Newer("0.1.0", Release("v0.2.0"))?.Version);
        Assert.Null(Updates.Newer("0.1.0", Release("v0.1")));
        Assert.Null(Updates.Newer("0.2.0", Release("v0.1.9")));
        Assert.Null(Updates.Newer("0.1.0", Release("v9.0.0", "https://example.com/bad")));
        Assert.Null(Updates.Newer("0.1.0", """{"message":"Not Found"}"""));
        Assert.Null(Updates.Newer("0.1.0", "not json"));
    }
}
