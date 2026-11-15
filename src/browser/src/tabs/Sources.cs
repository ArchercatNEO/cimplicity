using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Dialogs.Internal;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Cimplicity.Types;

namespace Cimplicity.Browser;

public class SourcesTab
{
    private Dictionary<string, Package> _packages;
    private List<KeyValuePair<string, Package>> _sortedPackages;
    private string? _selected;

    private Rectangle _nullPackage;
    private StackPanel _sources;
    private Border _package;
    private DockPanel _view;

    public SourcesTab()
    {
        HttpClient client = new();
        HttpRequestMessage request = new()
        {
            RequestUri = new Uri("http://localhost:8080/packages/c"),
            Method = HttpMethod.Get
        };
        
        var response = client.Send(request);
        var stream = response.Content.ReadAsStream();
        
        JsonSerializerOptions deserializeOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase    
        };

        var maybePackages = JsonSerializer.Deserialize<Dictionary<string, Package>>(stream, deserializeOptions);
        if (maybePackages == null)
        {
            Console.Error.WriteLine("ERROR: Bad JSON.");
            _packages = new();
            _sortedPackages = new();
            return;
        }
        
        _packages = maybePackages;
        _sortedPackages = Sort(_packages.ToList());

        _sources = new StackPanel();

        var sources = new TextBlock()
        {
            Text = "Source: http://localhost:8080/packages/c",
        };
        
        _sources.Children.Add(sources);

        _nullPackage = new Rectangle()
        {
            Fill = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        _package = new Border()
        {
            BorderThickness = new Thickness(5),
            Child = _nullPackage,
        };
        
        foreach (var (name, package) in _sortedPackages)
        {
            var packageView = MakeDetailed(name, package);
            var entry = MakeEntry(name, package, (_, _) =>
            {
                if (_selected == name)
                {
                    _selected = null;
                    _package.Child = _nullPackage;
                }
                else
                {
                    _selected = name;
                    _package.Child = packageView;
                }
            });
            _sources.Children.Add(entry);
        }

        _view = new DockPanel()
        {
            LastChildFill = true,
        };

        var sourcesWrapper = new Border()
        {
            Child = _sources,
            BorderThickness = new Thickness(5),
        };

        _view.Children.Add(sourcesWrapper);
        _view.Children.Add(_package);
    }

    public Control View()
    {
        return _view;
    }

    private List<KeyValuePair<string, Package>> Sort(List<KeyValuePair<string, Package>> packages)
    {
        // Mergesort
        if (packages.Count == 1)
        {
            // A list of size 1 is guaranteed to be sorted.
            return packages;
        }

        int midpoint = packages.Count / 2;
        var left = Sort(packages[..midpoint]);
        var right = Sort(packages[midpoint..]);

        List<KeyValuePair<string, Package>> next = new();
        int i = 0;
        int j = 0;
        while (i < left.Count && j < right.Count)
        {
            string leftName = left[i].Key;
            string rightName = right[j].Key;
            if (string.Compare(leftName, rightName) <= 0)
            {
                next.Add(left[i]);
                i += 1;
            }
            else
            {
                next.Add(right[j]);
                j += 1;
            }
        }

        while (i < left.Count)
        {
            next.Add(left[i]);
            i += 1;
        }

        while (j < right.Count)
        {
            next.Add(right[j]);
            j += 1;
        }

        return next;
    }

    private Control MakeEntry(string name, Package package, EventHandler<RoutedEventArgs> callback)
    {
        TextBlock label = new()
        {
            Text = name,
            HorizontalAlignment = HorizontalAlignment.Center    
        };

        Button button = new()
        {
            Content = label,
            Background = Brushes.DarkGray,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };

        button.Click += callback;
        return button;
    }

    private Control MakeDetailed(string name, Package package)
    {
        var title = new TextBlock()
        {
            Text = name,
            FontSize = 30
        };

        var stack = new StackPanel()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        
        stack.Children.Add(title);

        foreach (var version in package.Versions)
        {
            var versionLabel = new TextBlock()
            {
                Text = version.Key
            };
            
            stack.Children.Add(versionLabel);
        }

        return stack;
    }
}