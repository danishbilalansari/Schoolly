using System.Xml.Linq;

namespace Schoolly.ArchitectureTests;

public class ModuleBoundaryTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Schoolly.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Could not locate Schoolly.sln.");
    }

    [Fact]
    public void TargetFramework_is_declared_only_in_Directory_Build_props()
    {
        var root = FindRepoRoot();
        var csprojs = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                        !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

        foreach (var csproj in csprojs)
        {
            var doc = XDocument.Load(csproj);
            var tfm = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "TargetFramework");
            Assert.True(tfm is null,
                $"Project '{Path.GetRelativePath(root, csproj)}' must not declare <TargetFramework>; use Directory.Build.props.");
        }
    }

    [Fact]
    public void Modules_do_not_reference_other_modules_directly()
    {
        var root = FindRepoRoot();
        var modulesDir = Path.Combine(root, "src", "Modules");
        var moduleProjects = Directory.EnumerateFiles(modulesDir, "*.csproj", SearchOption.AllDirectories).ToList();

        Assert.NotEmpty(moduleProjects);

        foreach (var csproj in moduleProjects)
        {
            var doc = XDocument.Load(csproj);
            var refs = doc.Descendants()
                .Where(e => e.Name.LocalName == "ProjectReference")
                .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                .ToList();

            foreach (var r in refs)
            {
                var normalized = r.Replace('/', '\\');
                var isBuildingBlocks = normalized.Contains(@"\BuildingBlocks\", StringComparison.OrdinalIgnoreCase);
                Assert.True(isBuildingBlocks,
                    $"Module '{Path.GetFileName(csproj)}' must only reference BuildingBlocks (not '{r}'). Use Contracts/events instead.");
            }
        }
    }
}
