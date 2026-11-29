using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Cimplicity.Browser.Tabs;

public class RepositoryTab
{
    private StackPanel _view;
    private string? _sessionToken;

    public RepositoryTab(Repository repository)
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
            // TODO: display a warning that these fields are required.
            if (usernameInput.Text == null)
            {
                return;
            }

            if (passwordInput.Text == null)
            {
                return;
            }

            _sessionToken = repository.Register(usernameInput.Text, passwordInput.Text);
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