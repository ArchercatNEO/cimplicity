using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Cimplicity.Types;

namespace Cimplicity.Browser.Tabs;

public class SourcesTab
{
    private Repository _repository;
    private Dictionary<string, Package> _packages;
    private List<KeyValuePair<string, Package>> _sortedPackages;
    private string? _selected;

    private StackPanel _packagePanel;
    private Border _packageVersions;
    private Border _packageDetails;
    private DockPanel _view;

    public SourcesTab(Repository repository)
    {
        _repository = repository;
        _packages = new();
        _sortedPackages = new();
        _selected = null;

        Border packagesBorder = new()
        {
            BorderThickness = new Thickness(5)
        };

        StackPanel packagesSection = new();

        Button reload = new Button()
        {
            Content = "Reload: http://localhost:8080/packages/c"
        };

        reload.Click += (_, _) => Reload();

        _packagePanel = new StackPanel();

        packagesSection.Children.Add(reload);
        packagesSection.Children.Add(_packagePanel);
        packagesBorder.Child = packagesSection;

        _packageVersions = new Border()
        {
            BorderThickness = new Thickness(5)
        };

        _packageDetails = new Border()
        {
            BorderThickness = new Thickness(5)
        };

        _view = new DockPanel()
        {
            LastChildFill = true,
        };

        _view.Children.Add(packagesBorder);
        _view.Children.Add(_packageVersions);
        _view.Children.Add(_packageDetails);
    }

    public Control View()
    {
        return _view;
    }

    private void Reload()
    {
        var maybePackages = _repository.GetPackages();
        if (maybePackages == null)
        {
            return;
        }

        _packages = maybePackages;

        var ephemeralSpan = CollectionsMarshal.AsSpan(_packages.ToList());
        _sortedPackages = Sorter.Sort(ephemeralSpan, (left, right) =>
        {
            return string.Compare(left.Key, right.Key);
        });

        _packagePanel.Children.Clear();
        foreach (var (name, package) in _sortedPackages)
        {
            StackPanel packageVersions = new();
            foreach (var (version, packageVersion) in package.Versions)
            {
                Control details = MakeDetails(name, version, packageVersion);

                Control versionTab = MakeVersion(version, (_, _) =>
                {
                    _packageDetails.Child = details;
                });

                packageVersions.Children.Add(versionTab);
            }

            var entry = MakeEntry(name, (_, _) =>
            {
                if (_selected == name)
                {
                    _selected = null;
                    _packageVersions.Child = null;
                    _packageDetails.Child = null;
                }
                else
                {
                    _selected = name;
                    _packageVersions.Child = packageVersions;
                    _packageDetails.Child = null;
                }
            });

            _packagePanel.Children.Add(entry);
        }
    }

    private static Control MakeEntry(string name, EventHandler<RoutedEventArgs> callback)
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

    private static Control MakeVersion(string version, EventHandler<RoutedEventArgs> callback)
    {
        TextBlock label = new()
        {
            Text = version,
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

    private static Control MakeDetails(string name, string version, PackageVersion package)
    {
        TextBlock title = new TextBlock()
        {
            Text = $"{name} {version} [{package.Revision}]",
            FontSize = 50,
            FontWeight = FontWeight.Bold
        };

        StackPanel featuresSection = new StackPanel();

        TextBlock featuresTitle = new TextBlock()
        {
            Text = "Features",
            FontSize = 30,
            FontWeight = FontWeight.Bold
        };

        StackPanel featuresContent = new StackPanel();
        foreach (string feature in package.Features)
        {
            TextBlock featuresLabel = new TextBlock()
            {
                Text = feature
            };

            featuresContent.Children.Add(featuresLabel);
        }

        featuresSection.Children.Add(featuresTitle);
        featuresSection.Children.Add(featuresContent);

        StackPanel dependenciesSection = new StackPanel();

        TextBlock depedendenciesTitle = new TextBlock()
        {
            Text = "Depedencies",
            FontSize = 30,
            FontWeight = FontWeight.Bold
        };

        StackPanel dependenciesContent = new StackPanel();
        foreach (Dependency dep in package.Dependencies)
        {
            StackPanel dependencyStack = new();

            TextBlock summary = new TextBlock()
            {
                Text = $"{dep.Name} = {dep.Version}"
            };

            dependencyStack.Children.Add(summary);

            string optionals = string.Join(", ", dep.Optionals);
            TextBlock optionalBlock = new TextBlock()
            {
                Text = $"Optional: {optionals}"
            };

            dependencyStack.Children.Add(optionalBlock);

            foreach (var (feature, enablers) in dep.Features)
            {
                string sufficient = string.Join(", ", enablers);
                TextBlock featuresBlock = new TextBlock()
                {
                    Text = $"Feature: {feature} requires any of [{sufficient}]"
                };

                dependencyStack.Children.Add(featuresBlock);
            }

            dependenciesContent.Children.Add(dependencyStack);
        }

        dependenciesSection.Children.Add(depedendenciesTitle);
        dependenciesSection.Children.Add(dependenciesContent);

        StackPanel content = new StackPanel();
        content.Children.Add(title);
        content.Children.Add(featuresSection);
        content.Children.Add(dependenciesSection);
        return content;
    }
}