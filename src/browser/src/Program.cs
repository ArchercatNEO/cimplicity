using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Cimplicity.Browser;

static void Start(Application app, string[] args)
{
    var genericStyle = new FluentTheme();
    app.Styles.Add(genericStyle);

    var buttonStyle = new Style(el => el.OfType<Button>())
    {
        Setters =
        {
            new Setter(Button.FontSizeProperty, 16.0),
            new Setter(Button.BackgroundProperty, Brushes.DarkGray)
        }
    };

    app.Styles.Add(buttonStyle);

    var borderStyle = new Style(el => el.OfType<Border>())
    {
        Setters =
        {
            new Setter(Border.BackgroundProperty, Brushes.DarkSlateGray),
            new Setter(Border.BorderBrushProperty, Brushes.LightSlateGray),
        }
    };

    app.Styles.Add(borderStyle);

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
