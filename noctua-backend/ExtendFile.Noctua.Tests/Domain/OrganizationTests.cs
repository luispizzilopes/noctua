using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Organization.Constants;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Pastas e etiquetas (RN-A17 a RN-A20): cada regra no agregado, sem banco.</summary>
public class OrganizationTests
{
    private static Folder NewFolder(string name, Folder? parent = null, params string[] siblings)
    {
        var created = Folder.Create(name, parent, siblings, Now);
        Assert.False(created.IsError, created.IsError ? created.FirstError.Description : "");
        return created.Value;
    }

    private static Tag NewTag(string name) => Tag.Create(TagName.Create(name).Value, Now);

    // ---------- pastas

    [Fact]
    public void A_folder_gets_its_materialized_path_and_depth()
    {
        var projects = NewFolder("Projetos");
        var kerdos = NewFolder("Kerdos", projects);

        Assert.Equal(("Projetos", 1, null), (projects.Path, projects.Depth, projects.ParentId));
        Assert.Equal(("Projetos/Kerdos", 2, projects.Id), (kerdos.Path, kerdos.Depth, kerdos.ParentId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A/B")]
    [InlineData("A\\B")]
    public void Invalid_names_are_refused(string name)
        => Assert.Equal(OrganizationErrors.FolderNameInvalid, Folder.Create(name, null, [], Now).FirstError);

    [Fact]
    public void The_name_is_unique_within_the_same_parent_ignoring_case()
    {
        var result = Folder.Create(" kerdos ", null, ["Kerdos", "Outra"], Now);

        Assert.Equal(OrganizationErrors.FolderNameInUse, result.FirstError);
        // O mesmo nome em outro pai é permitido.
        Assert.False(Folder.Create("Kerdos", NewFolder("Projetos"), [], Now).IsError);
    }

    [Fact]
    public void The_fourth_level_is_refused()
    {
        var third = NewFolder("C", NewFolder("B", NewFolder("A")));

        Assert.Equal(3, third.Depth);
        Assert.Equal(OrganizationErrors.FolderDepthExceeded, Folder.Create("D", third, [], Now).FirstError);
    }

    [Fact]
    public void Moving_into_itself_or_into_a_subfolder_is_a_cycle()
    {
        var a = NewFolder("A");
        var b = NewFolder("B", a);
        var c = NewFolder("C", b);

        Assert.Equal(OrganizationErrors.FolderCycle, a.Move(a, [], [b, c], Now).FirstError);
        Assert.Equal(OrganizationErrors.FolderCycle, a.Move(c, [], [b, c], Now).FirstError);
        Assert.Equal("A", a.Path);
    }

    [Fact]
    public void Moving_recalculates_the_path_and_depth_of_every_descendant()
    {
        var a = NewFolder("A");
        var b = NewFolder("B", a);
        var c = NewFolder("C", b);
        var target = NewFolder("Destino");

        var moved = b.Move(target, [], [c], Now);

        Assert.False(moved.IsError);
        Assert.Equal(("Destino/B", 2, target.Id), (b.Path, b.Depth, b.ParentId));
        Assert.Equal(("Destino/B/C", 3), (c.Path, c.Depth));
    }

    [Fact]
    public void Moving_to_the_root_lifts_the_whole_branch_one_level_per_step()
    {
        var a = NewFolder("A");
        var b = NewFolder("B", a);
        var c = NewFolder("C", b);

        Assert.False(b.Move(null, [], [c], Now).IsError);

        Assert.Equal(("B", 1, null), (b.Path, b.Depth, b.ParentId));
        Assert.Equal(("B/C", 2), (c.Path, c.Depth));
    }

    [Fact]
    public void Moving_a_branch_that_would_pass_three_levels_is_refused_and_changes_nothing()
    {
        var a = NewFolder("A");
        var b = NewFolder("B", a);
        var c = NewFolder("C", b);
        var x = NewFolder("X");
        var y = NewFolder("Y", x);

        var moved = a.Move(y, [], [b, c], Now);

        Assert.Equal(OrganizationErrors.FolderDepthExceeded, moved.FirstError);
        Assert.Equal(("A", 1, "A/B/C", 3), (a.Path, a.Depth, c.Path, c.Depth));
    }

    [Fact]
    public void Moving_refuses_a_name_that_exists_in_the_new_parent()
    {
        var a = NewFolder("Kerdos", NewFolder("Antiga"));
        var other = NewFolder("Nova");

        Assert.Equal(OrganizationErrors.FolderNameInUse, a.Move(other, ["kerdos"], [], Now).FirstError);
    }

    [Fact]
    public void Renaming_recalculates_the_descendants_and_keeps_the_sibling_rule()
    {
        var a = NewFolder("Projetos");
        var b = NewFolder("Kerdos", a);
        var c = NewFolder("Plano", b);

        Assert.Equal(OrganizationErrors.FolderNameInUse, b.Rename("Outra", ["outra"], [c], Now).FirstError);
        Assert.False(b.Rename("Kerdos App", [], [c], Now).IsError);

        Assert.Equal("Projetos/Kerdos App", b.Path);
        Assert.Equal("Projetos/Kerdos App/Plano", c.Path);
    }

    [Fact]
    public void Deleting_lifts_the_children_and_their_descendants_to_the_parent()
    {
        var b = NewFolder("B");
        var c = NewFolder("C", b);
        var d = NewFolder("D", c);

        var lifted = b.LiftChildren([c], [c, d], [b.Name], Now);

        Assert.False(lifted.IsError);
        Assert.Equal(("C", 1, null), (c.Path, c.Depth, c.ParentId));
        Assert.Equal(("C/D", 2), (d.Path, d.Depth));
    }

    [Fact]
    public void Lifting_a_child_whose_name_exists_in_the_parent_is_refused()
    {
        var a = NewFolder("A");
        var b = NewFolder("B", a);
        var c = NewFolder("Kerdos", b);

        Assert.Equal(OrganizationErrors.FolderNameInUse, b.LiftChildren([c], [c], ["B", "kerdos"], Now).FirstError);
        Assert.Equal("A/B/Kerdos", c.Path);
    }

    [Theory]
    [InlineData("A/B/C", new[] { "A", "B", "C" })]
    [InlineData(" A / B ", new[] { "A", "B" })]
    public void Paths_are_split_into_names(string path, string[] expected) => Assert.Equal(expected, Folder.ParsePath(path));

    [Theory]
    [InlineData("")]
    [InlineData("A//B")]
    [InlineData("A/B/C/D")]
    public void Invalid_paths_are_not_parsed(string path) => Assert.Null(Folder.ParsePath(path));

    // ---------- etiquetas

    [Fact]
    public void Tag_names_are_trimmed_and_compared_without_case()
    {
        var name = TagName.Create("  Kerdos ");

        Assert.Equal(("Kerdos", "kerdos"), (name.Value.Value, name.Value.Normalized));
        Assert.Equal(TagName.Create("KERDOS").Value.Normalized, name.Value.Normalized);
    }

    [Fact]
    public void Accents_make_different_tags()
        => Assert.NotEqual(TagName.Create("financas").Value.Normalized, TagName.Create("finanças").Value.Normalized);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0123456789012345678901234567890")]
    public void Empty_and_long_names_are_refused(string raw) => Assert.Equal(OrganizationErrors.TagNameInvalid, TagName.Create(raw).FirstError);

    [Fact]
    public void A_name_with_exactly_the_limit_is_accepted() => Assert.False(TagName.Create(new string('a', 30)).IsError);

    [Fact]
    public void The_color_accepts_a_hex_value_and_can_be_cleared()
    {
        var tag = NewTag("kerdos");

        Assert.False(tag.SetColor("#3a7bd5").IsError);
        Assert.Equal("#3A7BD5", tag.Color);
        Assert.Equal(OrganizationErrors.TagColorInvalid, tag.SetColor("azul").FirstError);
        Assert.Equal("#3A7BD5", tag.Color);
        Assert.False(tag.SetColor("").IsError);
        Assert.Null(tag.Color);
    }

    [Fact]
    public void Renaming_a_tag_updates_the_name_and_the_normalized_name()
    {
        var tag = NewTag("kerdos");

        tag.Rename(TagName.Create("Kerdos App").Value);

        Assert.Equal(("Kerdos App", "kerdos app"), (tag.Name, tag.NormalizedName));
    }

    // ---------- automação: pasta e etiquetas

    [Fact]
    public void Equivalent_spellings_in_a_document_reuse_the_registered_tag()
    {
        var registered = NewTag("Kerdos");
        var rules = Rules() with { Tags = new Dictionary<string, Tag> { ["kerdos"] = registered } };

        var automation = Create(Doc() with { Tags = [" kerdos ", "KERDOS", "novo"] }, rules);

        Assert.Equal(["Kerdos", "novo"], automation.ToDocument().Tags);
        Assert.Contains(automation.Tags, t => t.TagId == registered.Id);
    }

    [Fact]
    public void Moving_to_a_folder_does_not_touch_the_definition()
    {
        var automation = Create();
        var before = AutomationSnapshots.Serialize(automation.ToDocument());
        var folderId = Guid.NewGuid();

        Assert.False(automation.MoveToFolder(folderId, Now.AddMinutes(1)).IsError);

        Assert.Equal(folderId, automation.FolderId);
        Assert.Equal(before, AutomationSnapshots.Serialize(automation.ToDocument()));
        Assert.False(automation.MoveToFolder(null, Now.AddMinutes(2)).IsError);
        Assert.Null(automation.FolderId);
    }

    [Fact]
    public void Adding_a_tag_is_idempotent()
    {
        var automation = Create();
        var tag = NewTag("kerdos");

        Assert.True(automation.AddTag(tag, Now).Value);
        Assert.False(automation.AddTag(tag, Now).Value);
        Assert.Single(automation.Tags);
        Assert.True(automation.RemoveTag(tag.Id, Now).Value);
        Assert.False(automation.RemoveTag(tag.Id, Now).Value);
    }

    [Fact]
    public void The_tag_limit_is_enforced_when_adding()
    {
        var automation = Create();
        for (var i = 0; i < Defaults.MaxTags; i++)
            Assert.True(automation.AddTag(NewTag($"t{i}"), Now).Value);

        Assert.Equal(OrganizationErrors.TagLimit, automation.AddTag(NewTag("extra"), Now).FirstError);
    }

    [Fact]
    public void An_archived_automation_refuses_tag_changes_but_still_accepts_a_merge()
    {
        var automation = Create();
        var old = NewTag("antiga");
        var target = NewTag("nova");
        automation.AddTag(old, Now);
        automation.Archive(Now);

        Assert.Equal(AutomationErrors.Archived, automation.AddTag(target, Now).FirstError);
        Assert.True(automation.ReplaceTag(old.Id, target, Now));
        Assert.Equal([target.Id], automation.Tags.Select(t => t.TagId));
    }

    [Fact]
    public void Replacing_a_tag_never_duplicates_when_the_target_is_already_there()
    {
        var automation = Create();
        var source = NewTag("financas");
        var target = NewTag("finanças");
        automation.AddTag(source, Now);
        automation.AddTag(target, Now);

        Assert.True(automation.ReplaceTag(source.Id, target, Now));

        Assert.Equal([target.Id], automation.Tags.Select(t => t.TagId));
        Assert.False(automation.ReplaceTag(source.Id, target, Now));
    }

    [Fact]
    public void Changing_tags_changes_the_document_but_moving_does_not_change_the_status()
    {
        var automation = Create();
        automation.AddTag(NewTag("kerdos"), Now);

        Assert.Equal(["kerdos"], automation.ToDocument().Tags);
        Assert.Equal(AutomationStatus.Draft, automation.Status);
    }
}
