using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis.MSBuild;

namespace CodeBridge.Extractor;

/// <summary>
/// Opens a Visual Studio solution with <see cref="MSBuildWorkspace"/> and runs
/// <see cref="ServiceWalker"/> across every project's syntax trees.
/// </summary>
public sealed class SolutionLoader
{
    // RegisterDefaults must be called exactly once, before MSBuildWorkspace is created.
    static SolutionLoader() => MSBuildLocator.RegisterDefaults();

    private readonly string _slnPath;

    /// <param name="slnPath">Absolute or relative path to the <c>.sln</c> file.</param>
    public SolutionLoader(string slnPath) => _slnPath = slnPath;

    /// <summary>
    /// Opens the solution, walks all compilable syntax trees, and returns
    /// extracted <see cref="MethodInfo"/> records across all projects.
    /// </summary>
    /// <returns>Flat list of method metadata from every service class found.</returns>
    public async Task<List<MethodInfo>> LoadAsync()
    {
        using var workspace = MSBuildWorkspace.Create();
        var solution = await workspace.OpenSolutionAsync(_slnPath);

        var walker = new ServiceWalker();

        foreach (var project in solution.Projects)
        {
            var compilation = await project.GetCompilationAsync();
            if (compilation is null) continue;

            foreach (var tree in compilation.SyntaxTrees)
                walker.Visit(await tree.GetRootAsync());
        }

        return walker.Results;
    }
}
