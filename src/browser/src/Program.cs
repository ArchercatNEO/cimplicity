using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Cimplicity.Browser;

static void Start(Application app, string[] args)
{
    var style = new Style();
    app.Styles.Add(style);

    var window = new App();
    window.Show();
    app.Run(window);
}

AppBuilder.Configure<Application>()
    .UseWayland()
    .UseSkia()
    .UseHarfBuzz()
    .Start(Start, args);

return 0;
