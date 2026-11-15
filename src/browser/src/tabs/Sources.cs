using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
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

    private StackPanel _sources;
    private Border _package;
    private StackPanel _view;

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
        
        foreach (var (name, package) in _sortedPackages)
        {
            var entry = MakeEntry(name, package, (_, _) =>
            {
                // TODO: update other stuff
                _selected = name;
                _package.Child = MakeDetailed(name, package);
            });
            _sources.Children.Add(entry);
        }

        _package = new Border()
        {
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Red,
            BorderThickness = new Thickness(2)
        };
        
        _view = new StackPanel()
        {
            Orientation = Orientation.Horizontal
        };
        
        _view.Children.Add(_sources);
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
        Button button = new()
        {
            Content = name,
            Background = Brushes.Gray,
            BorderBrush = Brushes.Aqua
        };

        button.Click += callback;
        return button;
    }

    private Control MakeDetailed(string name, Package package)
    {
        var stack = new StackPanel();

        var nameLabel = new TextBlock()
        {
            Text = name
        };
        
        stack.Children.Add(nameLabel);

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