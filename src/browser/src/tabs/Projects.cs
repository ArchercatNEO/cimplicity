using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Cimplicity.Types;

namespace Cimplicity.Browser;

public class ProjectsTab
{
    private TextBlock _name;
    private StackPanel _dependencies;
    private StackPanel _view;
    
    public ProjectsTab()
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

        _view = new StackPanel();
        foreach (var (name, configuration) in attrs.Packages)
        {
            var things = new StackPanel();
            
            _name = new TextBlock()
            {
                Text = name,
                FontSize = 30,
            };

            _dependencies = new StackPanel();
            foreach (var (depName, dep) in configuration.Dependencies.Libraries)
            {
                string content = $"{depName} = {dep.DrvPath}";
                var textBlock = new TextBlock()
                {
                    Text = content,
                    FontSize = 20
                };
                
                _dependencies.Children.Add(textBlock);
            }

            things.Children.Add(_name);
            things.Children.Add(_dependencies);
            _view.Children.Add(things);
        }
    }

    public Control View()
    {
        return _view;
    }
}