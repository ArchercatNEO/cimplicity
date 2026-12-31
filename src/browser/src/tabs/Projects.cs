using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Cimplicity.Types;

namespace Cimplicity.Browser.Tabs;

public class ProjectsTab
{
    private Repository _repository;
    private string? _expanded;
    private Rectangle _nullPackage;
    private StackPanel _projects;
    private Border _packageDetails;
    private TextBlock _packageLog;
    private DockPanel _view;

    public ProjectsTab(Repository repository)
    {
        _repository = repository;
        _expanded = null;

        _nullPackage = new Rectangle()
        {
            Fill = Brushes.Transparent
        };

        var reload = new Button()
        {
            Content = "Reload Projects",
        };

        reload.Click += (_, _) =>
        {
            ReloadAttrs();
        };

        _projects = new StackPanel()
        {
            Spacing = 1.0
        };

        var projectReload = new StackPanel();
        projectReload.Children.Add(reload);
        projectReload.Children.Add(_projects);

        var projecrReloadPanel = new Border()
        {
            BorderThickness = new Thickness(5),
            Child = projectReload,
        };

        _packageDetails = new Border()
        {
            BorderThickness = new Thickness(5),
            Child = _nullPackage
        };

        _packageLog = new TextBlock()
        {
            Text = "Nix built"
        };

        Border packageLogBorder = new Border()
        {
            BorderThickness = new Thickness(5),
            Child = _packageLog
        };

        StackPanel packageSection = new StackPanel();
        packageSection.Children.Add(_packageDetails);
        packageSection.Children.Add(packageLogBorder);

        _view = new DockPanel();
        _view.Children.Add(projecrReloadPanel);
        _view.Children.Add(packageSection);
    }

    public Control View()
    {
        return _view;
    }

    private string GetGitHash(Configuration metadata)
    {
        Process git = new();
        git.StartInfo.FileName = "git";
        git.StartInfo.Arguments = $"rev-parse {metadata.Rev}^{{tree}}";
        git.StartInfo.RedirectStandardOutput = true;

        git.Start();
        git.WaitForExit();
        string treeHashHex = git.StandardOutput.ReadToEnd().Trim();
        byte[] treeHashBase64Bytes = Convert.FromHexString(treeHashHex);
        string treeHashBase64 = Convert.ToBase64String(treeHashBase64Bytes);
        return $"sha1-{treeHashBase64}";
    }

    private void ReloadAttrs()
    {
        string? projectPath = Environment.GetEnvironmentVariable("NIX_ATTRS_LOCAL_JSON_FILE");
        if (projectPath == null)
        {
            Console.Error.WriteLine("ERROR: Nothing here");
            return;
        }

        string projectJson = File.ReadAllText(projectPath);
        JsonSerializerOptions deserializeOptions = new JsonSerializerOptions()
        {
            IncludeFields = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        StructuredAttrs? attrs = JsonSerializer.Deserialize<StructuredAttrs>(projectJson, deserializeOptions);
        if (attrs == null)
        {
            Console.Error.WriteLine("ERROR: Invalid JSON.");
            return;
        }

        _expanded = null;
        _packageDetails.Child = _nullPackage;
        _projects.Children.Clear();
        foreach (var (name, package) in attrs.Packages)
        {
            var view = MakeExpandedView(name, package, (sender, args) =>
            {
                List<Dependency> dependencies = new();
                foreach (var (name, library) in package.Dependencies.Libraries)
                {
                    Dependency dependency = new()
                    {
                        Name = name,
                        Version = library.Version,
                        Optionals = library.Optionals,
                        Features = library.Features,
                    };

                    dependencies.Add(dependency);
                }

                foreach (var (name, local) in package.Dependencies.Local)
                {
                    Dependency dependency = new()
                    {
                        Name = name,
                        Version = local.Version,
                        Optionals = local.Optionals,
                        Features = local.Features,
                    };

                    dependencies.Add(dependency);
                }

                PackageMetadata publish = new()
                {
                    Name = package.Name,
                    Repository = package.Repository,
                    Summary = package.Description,
                    Version = package.Version,
                    Revision = package.Rev,
                    Hash = GetGitHash(package),
                    Features = package.Features,
                    Dependencies = dependencies,
                };

                try
                {
                    _repository.PublishV1("", publish);
                    _packageLog.Text = $"Published {package.Name} v{package.Version}";
                    _packageLog.Foreground = Brushes.Black;
                }
                catch (CimplicityBrowserException e)
                {
                    _packageLog.Text = e.Message;
                    _packageLog.Foreground = Brushes.Red;
                }
            }, (_, _) =>
            {
                Process nix = new Process();
                nix.StartInfo.FileName = "nix";
                nix.StartInfo.Arguments = $"run .#{name}";
                nix.StartInfo.RedirectStandardOutput = true;

                nix.Start();
                nix.WaitForExit();

                _packageLog.Text = nix.StandardOutput.ReadToEnd();
            });

            var sidebar = MakeExpandButton(name, package, (sender, args) =>
            {
                if (_expanded == name)
                {
                    _expanded = null;
                    _packageDetails.Child = _nullPackage;
                }
                else
                {
                    _expanded = name;
                    _packageDetails.Child = view;
                }
            });

            _projects.Children.Add(sidebar);
        }
    }

    private static Control MakeExpandButton(string name, Configuration package, EventHandler<RoutedEventArgs> callback)
    {
        string id = $"{name} ({package.Version})";
        var button = new Button()
        {
            Content = id,
        };

        button.Click += callback;

        return button;
    }

    private static Control MakeExpandedView(string name, Configuration package, EventHandler<RoutedEventArgs> callback, EventHandler<RoutedEventArgs> nixRun)
    {
        var content = new StackPanel();

        var header = new StackPanel()
        {
            Orientation = Orientation.Horizontal
        };

        var headerTitle = new TextBlock()
        {
            Text = name,
            FontSize = 30
        };

        var headerPublish = new Button()
        {
            Content = "Publish"
        };

        headerPublish.Click += callback;

        var headerNixBuild = new Button()
        {
            Content = "Nix Run"
        };

        headerNixBuild.Click += nixRun;

        header.Children.Add(headerTitle);
        header.Children.Add(headerPublish);
        header.Children.Add(headerNixBuild);

        var featureHeader = new TextBlock()
        {
            Text = "Features",
            FontSize = 20,
        };

        var features = new StackPanel();
        foreach (string feature in package.Features)
        {
            var featureBlock = new TextBlock()
            {
                Text = feature
            };

            features.Children.Add(featureBlock);
        }

        var depedencyHeader = new TextBlock()
        {
            Text = "Dependencies",
            FontSize = 20,
        };

        var dependencies = new StackPanel();
        foreach (var (depName, dep) in package.Dependencies.Libraries)
        {
            var id = $"{depName} = {dep.Version}";
            var depBlock = new TextBlock()
            {
                Text = id
            };

            dependencies.Children.Add(depBlock);
        }

        foreach (var (depName, dep) in package.Dependencies.Local)
        {
            var id = $"{depName} (local) = {dep.Version}";
            var depBlock = new TextBlock()
            {
                Text = id
            };

            dependencies.Children.Add(depBlock);
        }

        content.Children.Add(header);
        content.Children.Add(featureHeader);
        content.Children.Add(features);
        content.Children.Add(depedencyHeader);
        content.Children.Add(dependencies);

        return content;
    }
}