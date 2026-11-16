using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Cimplicity.Types;

namespace Cimplicity.Browser;

public class SourcesTab
{
    private HttpClient _client;
    private Dictionary<string, Package> _packages;
    private List<KeyValuePair<string, Package>> _sortedPackages;
    private string? _selected;

    private Button _reload;
    private StackPanel _sources;
    private Rectangle _nullPackage;
    private Border _package;
    private DockPanel _view;

    public SourcesTab()
    {
        _client = new();
        _packages = new();
        _sortedPackages = new();
        _selected = null;
        
        _sources = new StackPanel();

        _reload = new Button()
        {
            Content = "Reload: http://localhost:8080/packages/c",
        };

        _reload.Click += (_, _) => Reload();
        
        _sources.Children.Add(_reload);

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

        Reload();
    }

    public Control View()
    {
        return _view;
    }

    private void Reload()
    {
        HttpRequestMessage request = new()
        {
            RequestUri = new Uri("http://localhost:8080/packages/c"),
            Method = HttpMethod.Get
        };
        
        HttpResponseMessage response;
        try
        {
            response = _client.Send(request);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: {e.Message}");
            return;
        }
         
        var stream = response.Content.ReadAsStream();
        
        JsonSerializerOptions deserializeOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase    
        };

        var maybePackages = JsonSerializer.Deserialize<Dictionary<string, Package>>(stream, deserializeOptions);
        if (maybePackages == null)
        {
            Console.Error.WriteLine("ERROR: Bad JSON.");
            return;
        }
        
        _packages = maybePackages;

        var ephemeralSpan = CollectionsMarshal.AsSpan(_packages.ToList());
        _sortedPackages = Sorter.Sort(ephemeralSpan, (left, right) =>
        {
            return string.Compare(left.Key, right.Key);
        });

        _sources.Children.Clear();
        _sources.Children.Add(_reload);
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
    }

    private static Control MakeEntry(string name, Package package, EventHandler<RoutedEventArgs> callback)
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

    private static Control MakeDetailed(string name, Package package)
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