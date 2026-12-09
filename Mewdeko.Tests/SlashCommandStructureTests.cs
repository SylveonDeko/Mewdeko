using System.Reflection;
using Discord.Interactions;
using Mewdeko.Common.Attributes.TextCommands;

namespace Mewdeko.Tests;

/// <summary>
///     Guards the shape of the slash command tree against Discord's registration limits.
/// </summary>
[TestFixture]
public class SlashCommandStructureTests
{
    private const int MaxTopLevel = 90;
    private const int MaxOptions = 25;

    private static readonly Lazy<SlashTree> Tree = new(BuildTree);

    /// <summary>
    ///     Top level slash commands must stay well under the limit of 100 so one more group never breaks registration.
    /// </summary>
    [Test]
    public void TopLevelCommandCountLeavesHeadroom()
    {
        var count = Tree.Value.TopLevelCount;
        TestContext.Progress.WriteLine($"Top level slash commands: {count} of {MaxTopLevel} allowed by this test, 100 by Discord");

        var names = Tree.Value.Groups.Select(g => "/" + g.Name).Concat(Tree.Value.Commands.Select(c => "/" + c.Name));
        Assert.That(count, Is.LessThanOrEqualTo(MaxTopLevel),
            $"{count} top level slash commands exceeds {MaxTopLevel}: {string.Join(", ", names.Order())}");
    }

    /// <summary>
    ///     A top level command holds at most 25 subcommands and subcommand groups together.
    /// </summary>
    [Test]
    public void TopLevelCommandsHoldAtMostTwentyFiveOptions()
    {
        var failures = Tree.Value.Groups
            .Where(g => g.OptionCount > MaxOptions)
            .Select(g => $"/{g.Name} has {g.OptionCount} options ({g.Commands.Count} subcommands and {g.Groups.Count} groups) in {g.Source}")
            .ToList();

        Assert.That(failures, Is.Empty, string.Join("\n", failures));
    }

    /// <summary>
    ///     A subcommand group holds at most 25 subcommands.
    /// </summary>
    [Test]
    public void SubcommandGroupsHoldAtMostTwentyFiveSubcommands()
    {
        var failures = Tree.Value.Groups
            .SelectMany(g => g.Groups.Select(sub => (Path: $"/{g.Name} {sub.Name}", Group: sub)))
            .Where(x => x.Group.Commands.Count > MaxOptions)
            .Select(x => $"{x.Path} has {x.Group.Commands.Count} subcommands in {x.Group.Source}")
            .ToList();

        Assert.That(failures, Is.Empty, string.Join("\n", failures));
    }

    /// <summary>
    ///     Nothing may nest deeper than command, subcommand group, subcommand.
    /// </summary>
    [Test]
    public void NothingNestsDeeperThanGroupAndSubcommand()
    {
        var failures = Tree.Value.Groups
            .SelectMany(g => g.Groups.SelectMany(sub => sub.Groups.Select(deep => $"/{g.Name} {sub.Name} {deep.Name} is a group inside a group inside a group in {deep.Source}")))
            .ToList();

        Assert.That(failures, Is.Empty, string.Join("\n", failures));
    }

    /// <summary>
    ///     Names inside one command or group must be unique, or Discord rejects the registration.
    /// </summary>
    [Test]
    public void NamesAreUniqueInsideEachGroup()
    {
        var failures = new List<string>();
        foreach (var group in Tree.Value.Groups)
            CollectDuplicates(group, "/" + group.Name, failures);

        var topLevel = Tree.Value.Groups.Select(g => g.Name).Concat(Tree.Value.Commands.Select(c => c.Name))
            .GroupBy(n => n).Where(g => g.Count() > 1).Select(g => $"top level name '{g.Key}' is used {g.Count()} times");
        failures.AddRange(topLevel);

        Assert.That(failures, Is.Empty, string.Join("\n", failures));
    }

    private static void CollectDuplicates(SlashGroup group, string path, List<string> failures)
    {
        var names = group.Commands.Select(c => c.Name).Concat(group.Groups.Select(g => g.Name));
        foreach (var duplicate in names.GroupBy(n => n).Where(g => g.Count() > 1))
            failures.Add($"{path} uses the name '{duplicate.Key}' {duplicate.Count()} times in {group.Source}");

        foreach (var sub in group.Groups)
            CollectDuplicates(sub, $"{path} {sub.Name}", failures);
    }

    private static SlashTree BuildTree()
    {
        var tree = new SlashTree();
        var modules = typeof(Cmd).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && !t.IsNested && typeof(IInteractionModuleBase).IsAssignableFrom(t));

        foreach (var module in modules)
        {
            if (module.GetCustomAttribute<GroupAttribute>(false) != null)
                tree.Groups.Add(BuildGroup(module));
            else
                Collect(module, tree);
        }

        return tree;
    }

    private static void Collect(Type type, SlashTree tree)
    {
        foreach (var command in SlashCommands(type))
            tree.Commands.Add(command);

        foreach (var nested in NestedModules(type))
        {
            if (nested.GetCustomAttribute<GroupAttribute>(false) != null)
                tree.Groups.Add(BuildGroup(nested));
            else
                Collect(nested, tree);
        }
    }

    private static SlashGroup BuildGroup(Type type)
    {
        var group = new SlashGroup(type.GetCustomAttribute<GroupAttribute>(false)!.Name, type.FullName!);
        Fill(group, type);
        return group;
    }

    private static void Fill(SlashGroup group, Type type)
    {
        group.Commands.AddRange(SlashCommands(type));

        foreach (var nested in NestedModules(type))
        {
            if (nested.GetCustomAttribute<GroupAttribute>(false) != null)
                group.Groups.Add(BuildGroup(nested));
            else
                Fill(group, nested);
        }
    }

    private static IEnumerable<SlashLeaf> SlashCommands(Type type)
    {
        return type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(m => (Method: m, Attribute: m.GetCustomAttribute<SlashCommandAttribute>()))
            .Where(x => x.Attribute != null)
            .Select(x => new SlashLeaf(x.Attribute!.Name, $"{type.FullName}.{x.Method.Name}"));
    }

    private static IEnumerable<Type> NestedModules(Type type)
    {
        return type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
            .Where(n => !n.IsAbstract && typeof(IInteractionModuleBase).IsAssignableFrom(n));
    }

    private sealed record SlashLeaf(string Name, string Source);

    private sealed class SlashGroup(string name, string source)
    {
        public string Name { get; } = name;
        public string Source { get; } = source;
        public List<SlashLeaf> Commands { get; } = [];
        public List<SlashGroup> Groups { get; } = [];
        public int OptionCount => Commands.Count + Groups.Count;
    }

    private sealed class SlashTree
    {
        public List<SlashGroup> Groups { get; } = [];
        public List<SlashLeaf> Commands { get; } = [];
        public int TopLevelCount => Groups.Count + Commands.Count;
    }
}
