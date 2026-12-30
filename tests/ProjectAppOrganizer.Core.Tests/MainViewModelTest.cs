using ProjectAppOrganizer.Core.Models;
using ProjectAppOrganizer.Core.Persistence;
using ProjectAppOrganizer.Core.Tests.Fakes;
using ProjectAppOrganizer.Core.Terminals;
using ProjectAppOrganizer.Core.ViewModels;
using ProjectAppOrganizer.Core.Windows;

namespace ProjectAppOrganizer.Core.Tests;

public class MainViewModelTest
{
    private sealed class InMemoryStore : IProjectStore
    {
        public List<Project> Saved = new();
        public IList<Project> Seed = new List<Project>();
        public IList<Project> Load() => Seed;
        public void Save(IEnumerable<Project> projects) => Saved = projects.ToList();
    }

    private sealed class NullLauncher : ITerminalLauncher
    {
        public nint Launch(TerminalProfile profile) => 1;
    }

    private static MainViewModel Make(InMemoryStore store)
    {
        var wm = new FakeWindowManager();
        return new MainViewModel(
            store,
            project => new ProjectViewModel(
                project, wm, new NullLauncher(), new StageManager(wm),
                () => new PixelRect(0, 0, 10, 10)));
    }

    [Fact]
    public void Load_PopulatesProjectsFromStore()
    {
        var store = new InMemoryStore { Seed = new List<Project> { new() { Name = "A" }, new() { Name = "B" } } };
        var vm = Make(store);

        vm.Load();

        Assert.Equal(2, vm.Projects.Count);
        Assert.Equal("A", vm.SelectedProject!.Project.Name);
    }

    [Fact]
    public void AddProject_AddsSelectsAndIsAvailableImmediately()
    {
        var vm = Make(new InMemoryStore());

        vm.AddProject("New");

        Assert.Single(vm.Projects);
        Assert.Equal("New", vm.SelectedProject!.Project.Name);
    }

    [Fact]
    public void RemoveProject_RemovesAndReselects()
    {
        var vm = Make(new InMemoryStore());
        vm.AddProject("A");
        vm.AddProject("B");
        var a = vm.Projects[0];

        vm.RemoveProject(a);

        Assert.Single(vm.Projects);
        Assert.Equal("B", vm.SelectedProject!.Project.Name);
    }

    [Fact]
    public void Save_WritesUnderlyingProjectsToStore()
    {
        var store = new InMemoryStore();
        var vm = Make(store);
        vm.AddProject("A");

        vm.Save();

        Assert.Single(store.Saved);
        Assert.Equal("A", store.Saved[0].Name);
    }

    private static MainViewModel MakeWith(InMemoryStore store, params string[] names)
    {
        var vm = Make(store);
        foreach (var n in names) vm.AddProject(n);
        return vm;
    }

    private static string Names(IEnumerable<ProjectViewModel> list) =>
        string.Join(",", list.Select(p => p.Project.Name));

    [Fact]
    public void Load_SplitsProjectsIntoActiveAndArchived()
    {
        var store = new InMemoryStore
        {
            Seed = new List<Project>
            {
                new() { Name = "A", IsArchived = true },
                new() { Name = "B" },
                new() { Name = "C", IsArchived = true },
            }
        };
        var vm = Make(store);

        vm.Load();

        Assert.Equal("B", Names(vm.ActiveProjects));
        Assert.Equal("A,C", Names(vm.ArchivedProjects));
        Assert.Equal("B", vm.SelectedProject!.Project.Name);
    }

    [Theory]
    [InlineData(0, 3, "B,C,A")]   // drop after the last item
    [InlineData(0, 2, "B,A,C")]
    [InlineData(2, 0, "C,A,B")]
    [InlineData(1, 99, "A,C,B")]  // clamped
    public void MoveProject_ReordersWithinSection(int from, int insertAt, string expected)
    {
        var vm = MakeWith(new InMemoryStore(), "A", "B", "C");

        Assert.True(vm.MoveProject(vm.ActiveProjects[from], archived: false, insertAt));

        Assert.Equal(expected, Names(vm.ActiveProjects));
    }

    [Theory]
    [InlineData(1, 1)]   // dropped just above itself
    [InlineData(1, 2)]   // dropped just below itself
    public void MoveProject_OntoOwnSlot_ChangesNothing(int from, int insertAt)
    {
        var vm = MakeWith(new InMemoryStore(), "A", "B", "C");

        Assert.False(vm.MoveProject(vm.ActiveProjects[from], archived: false, insertAt));

        Assert.Equal("A,B,C", Names(vm.ActiveProjects));
    }

    [Fact]
    public void MoveProject_AcrossSections_ArchivesRestoresAndKeepsSelection()
    {
        var store = new InMemoryStore();
        var vm = MakeWith(store, "A", "B", "C");
        var b = vm.ActiveProjects[1];
        vm.SelectedProject = b;

        vm.MoveProject(vm.ActiveProjects[2], archived: true, 0);   // C
        vm.MoveProject(b, archived: true, 0);                      // B above C

        Assert.Equal("A", Names(vm.ActiveProjects));
        Assert.Equal("B,C", Names(vm.ArchivedProjects));
        Assert.True(b.Project.IsArchived);
        Assert.Same(b, vm.SelectedProject);

        vm.MoveProject(b, archived: false, 0);

        Assert.Equal("B,A", Names(vm.ActiveProjects));
        Assert.False(b.Project.IsArchived);

        vm.Save();
        Assert.Equal("B,A,C", string.Join(",", store.Saved.Select(p => p.Name)));
        Assert.True(store.Saved[2].IsArchived);
    }

    [Fact]
    public void RemoveProject_LastInItsSection_SelectsFromTheOther()
    {
        var vm = MakeWith(new InMemoryStore(), "A", "B");
        var b = vm.ActiveProjects[1];
        vm.MoveProject(b, archived: true, 0);
        vm.SelectedProject = b;

        vm.RemoveProject(b);

        Assert.Empty(vm.ArchivedProjects);
        Assert.Equal("A", vm.SelectedProject!.Project.Name);
    }
}
