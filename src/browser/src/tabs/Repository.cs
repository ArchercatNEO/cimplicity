using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Cimplicity.Browser.Tabs;

public class RepositoryTab
{
    private StackPanel _view;

    public RepositoryTab()
    {
        var usernameLabel = new TextBlock()
        {
            Text = "Username: "    
        };

        var usernameInput = new TextBox();
        
        var username = new StackPanel()
        {
            Orientation = Orientation.Horizontal
        };

        username.Children.Add(usernameLabel);
        username.Children.Add(usernameInput);

        var passwordLabel = new TextBlock()
        {
            Text = "Password: "    
        };

        var passwordInput = new TextBox();
        
        var password = new StackPanel()
        {
            Orientation = Orientation.Horizontal
        };

        password.Children.Add(passwordLabel);
        password.Children.Add(passwordInput);
        
        
        var submit = new Button()
        {
            Content = "Register"
        };

        submit.Click += (_, _) =>
        {
            var url = $"http://auth?username={usernameInput.Text}&password={passwordInput.Text}";  
        };

        _view = new StackPanel();
        _view.Children.Add(username);
        _view.Children.Add(password);
        _view.Children.Add(submit);
    }

    public Control View()
    {
        return _view;
    }
}