using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Cimplicity.Browser.Tabs;

namespace Cimplicity.Browser;

internal enum Expanded
{
    None,
    Projects,
    Sources,
    Repository,
}

public class App : Window
{
    private Repository _repository;
    private Expanded _expanded;

    private DockPanel _dock;
    private Border _contentView;
    private Rectangle _nullState;
    private ProjectsTab _projects;
    private SourcesTab _sources;
    private RepositoryTab _repositoryTab;

    public App()
    {
        Title = "Cimplicity";
        Width = 1280;
        Height = 720;

        _dock = new DockPanel()
        {
            LastChildFill = true
        };

        var sidebar = new StackPanel();
        var sidebarPanel = new Border()
        {
            BorderThickness = new Thickness(5),
            Child = sidebar
        };

        _repository = new Repository();

        _expanded = Expanded.None;

        _projects = new ProjectsTab(_repository);
        var projectsButton = MakeTab("Projects", (_, _) => ExpandTab(Expanded.Projects));
        sidebar.Children.Add(projectsButton);

        _sources = new SourcesTab(_repository);
        var sourcesButton = MakeTab("Sources", (_, _) => ExpandTab(Expanded.Sources));
        sidebar.Children.Add(sourcesButton);

        _repositoryTab = new RepositoryTab(_repository);
        var repositoryButton = MakeTab("Repository", (_, _) => ExpandTab(Expanded.Repository));
        sidebar.Children.Add(repositoryButton);

        _nullState = new Rectangle()
        {
            Fill = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        _contentView = new Border()
        {
            BorderThickness = new Thickness(5),
            Child = _nullState
        };

        _dock.Children.Add(sidebarPanel);
        _dock.Children.Add(_contentView);

        Content = _dock;
    }

    private Control MakeTab(string label, EventHandler<RoutedEventArgs> callback)
    {
        var button = new Button()
        {
            Content = label,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        button.Click += callback;

        return button;
    }

    private void ExpandTab(Expanded tab)
    {
        if (tab == _expanded)
        {
            _contentView.Child = _nullState;
            _expanded = Expanded.None;
            return;
        }

        _expanded = tab;

        switch (tab)
        {
            case Expanded.None:
                {
                    _contentView.Child = _nullState;
                    break;
                }
            case Expanded.Projects:
                {
                    _contentView.Child = _projects.View();
                    break;
                }
            case Expanded.Sources:
                {
                    _contentView.Child = _sources.View();
                    break;
                }
            case Expanded.Repository:
                {
                    _contentView.Child = _repositoryTab.View();
                    break;
                }
            default:
                {
                    Console.Error.WriteLine("ERROR: Invalid expanded value");
                    break;
                }
        }
    }
}