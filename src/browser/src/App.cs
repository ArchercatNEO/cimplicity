using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.Media;

namespace Cimplicity.Browser;

internal enum Expanded
{
    None,
    Projects,
    Sources,
}

public class App : Window
{
    private Expanded _expanded;

    private DockPanel _dock;
    private ProjectsTab _projects;
    private SourcesTab _sources;
    
    public App()
    {
        Title = "Cimplicity";
        Width = 1280;
        Height = 720;

        _dock = new DockPanel()
        {
            LastChildFill = true
        };

        var sidebar = new StackPanel()
        {

        };
        
        _expanded = Expanded.None;
        
        _projects = new ProjectsTab();
        var projectsButton = MakeTab("Projects", (_, _) => ExpandTab(Expanded.Projects));
        sidebar.Children.Add(projectsButton);
        
        _sources = new SourcesTab();
        var sourcesButton = MakeTab("Sources", (_, _) => ExpandTab(Expanded.Sources));
        sidebar.Children.Add(sourcesButton);
        
        var border = new Border()
        {
            Background = Brushes.Red,
            Width = 720,
            Height = 666,
        };
        
        _dock.Children.Add(sidebar);
        _dock.Children.Add(border);

        Content = _dock;
    }

    private Control MakeTab(string label, EventHandler<RoutedEventArgs> callback)
    {
        var button = new Button()
        {
            Content = label,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = Brushes.Transparent
        };

        button.Click += callback;

        var white = new Color(255, 0, 0, 0);
        var grey = new Color(255, 200, 200, 200);
        
        var border = new Border()
        {
            Child = button,
            Background = new SolidColorBrush(grey),
            BorderBrush = new SolidColorBrush(white),
            BorderThickness = new Thickness(1),
        };

        return border;
    }

    private void ExpandTab(Expanded tab)
    {
        if (tab == _expanded)
        {
            var border = new Border()
            {
                Background = Brushes.Red,
                Width = 720,
                Height = 666,
            };

            int len = _dock.Children.Count - 1;
            _dock.Children[len] = border;
            
            _expanded = Expanded.None;
            return;
        }

        _expanded = tab;
        
        switch (tab)
        {
            case Expanded.None:
            {
                var border = new Border()
                {
                    Background = Brushes.Red,
                    Width = 720,
                    Height = 666,
                };

                int len = _dock.Children.Count - 1;
                _dock.Children[len] = border;
                break;
            }
            case Expanded.Projects:
            {
                int len = _dock.Children.Count - 1;
                _dock.Children[len] = _projects.View();
                break;
            }
            case Expanded.Sources:
            {
                int len = _dock.Children.Count - 1;
                _dock.Children[len] = _sources.View();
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