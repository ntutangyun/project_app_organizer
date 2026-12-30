using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ProjectAppOrganizer.Core.Models;
using ProjectAppOrganizer.Core.Persistence;

namespace ProjectAppOrganizer.Core.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IProjectStore _store;
    private readonly Func<Project, ProjectViewModel> _factory;

    [ObservableProperty] private ProjectViewModel? _selectedProject;

    public MainViewModel(IProjectStore store, Func<Project, ProjectViewModel> factory)
    {
        _store = store;
        _factory = factory;
    }

    /// <summary>The two rail sections. Order within each is the user's own (drag to sort).</summary>
    public ObservableCollection<ProjectViewModel> ActiveProjects { get; } = new();
    public ObservableCollection<ProjectViewModel> ArchivedProjects { get; } = new();

    /// <summary>Every project: active first, then archived, each in display order.</summary>
    public IReadOnlyList<ProjectViewModel> Projects => ActiveProjects.Concat(ArchivedProjects).ToList();

    private ObservableCollection<ProjectViewModel> SectionOf(bool archived) =>
        archived ? ArchivedProjects : ActiveProjects;

    public void Load()
    {
        ActiveProjects.Clear();
        ArchivedProjects.Clear();
        foreach (var p in _store.Load())
            SectionOf(p.IsArchived).Add(_factory(p));
        SelectedProject = Projects.FirstOrDefault();
    }

    public void AddProject(string name)
    {
        var vm = _factory(new Project { Name = name });
        ActiveProjects.Add(vm);
        SelectedProject = vm;
    }

    public void RemoveProject(ProjectViewModel vm)
    {
        var section = SectionOf(vm.Project.IsArchived);
        var index = section.IndexOf(vm);
        if (!section.Remove(vm)) return;
        if (ReferenceEquals(SelectedProject, vm))
            SelectedProject = section.ElementAtOrDefault(Math.Max(0, index - 1)) ?? Projects.FirstOrDefault();
    }

    /// <summary>
    /// Move a project to <paramref name="index"/> of the active or archived section.
    /// The index is an insertion point in that section as it is shown now, i.e. before
    /// the project is taken out of its old place; out-of-range values are clamped.
    /// Returns false when nothing changed.
    /// </summary>
    public bool MoveProject(ProjectViewModel vm, bool archived, int index)
    {
        var from = SectionOf(vm.Project.IsArchived);
        var to = SectionOf(archived);
        var oldIndex = from.IndexOf(vm);
        if (oldIndex < 0) return false;
        index = Math.Clamp(index, 0, to.Count);

        if (ReferenceEquals(from, to))
        {
            if (index > oldIndex) index--;   // the slot left behind shifts later items up
            if (index == oldIndex) return false;
            from.Move(oldIndex, index);
            return true;
        }

        from.RemoveAt(oldIndex);
        vm.Project.IsArchived = archived;
        to.Insert(index, vm);
        return true;
    }

    public void Save() => _store.Save(Projects.Select(p => p.Project));

    public void ReleaseAll()
    {
        foreach (var project in Projects)
            project.ReleaseAll();
    }

    public void CloseAll()
    {
        foreach (var project in Projects)
            project.CloseAll();
    }
}
