using ExtendFile.Noctua.Domain.Common;

namespace ExtendFile.Noctua.Tests.Domain;

public class PathComparisonTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine("projetos", "App"));

    [Fact]
    public void A_path_inside_the_root_is_inside_and_the_root_itself_is_not()
    {
        Assert.True(PathComparison.IsInside(Root, Path.Combine(Root, "src", "a.cs")));
        Assert.False(PathComparison.IsInside(Root, Root));
    }

    [Fact]
    public void A_sibling_with_the_same_prefix_is_not_inside()
        => Assert.False(PathComparison.IsInside(Root, Root + "-outro" + Path.DirectorySeparatorChar + "a.cs"));

    [Fact]
    public void Case_matters_only_on_linux()
    {
        var inside = Path.Combine(Root.ToUpperInvariant(), "a.cs");

        Assert.Equal(!OperatingSystem.IsLinux(), PathComparison.IsInside(Root, inside));
        Assert.Equal(!OperatingSystem.IsLinux(), PathComparison.Same(Root, Root.ToUpperInvariant()));
    }

    [Fact]
    public void A_trailing_separator_does_not_change_the_result()
        => Assert.True(PathComparison.Same(Root, Root + Path.DirectorySeparatorChar));

    [Fact]
    public void An_explicit_comparison_overrides_the_system_default()
        => Assert.True(PathComparison.IsInside(Root, Path.Combine(Root.ToUpperInvariant(), "a"), StringComparison.OrdinalIgnoreCase));
}
