using System.Text;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Cimplicity.Browser.Tabs;

public class RepositoryTab
{
    private TextBox _usernameInput;
    private TextBox _passwordInput;
    private TextBlock _authResult;
    private StackPanel _view;

    public RepositoryTab(Repository repository)
    {
        var usernameLabel = new TextBlock()
        {
            Text = "Username: "
        };

        _usernameInput = new TextBox();

        var username = new StackPanel()
        {
            Orientation = Orientation.Horizontal
        };

        username.Children.Add(usernameLabel);
        username.Children.Add(_usernameInput);

        var passwordLabel = new TextBlock()
        {
            Text = "Password: "
        };

        _passwordInput = new TextBox();

        var password = new StackPanel()
        {
            Orientation = Orientation.Horizontal
        };

        password.Children.Add(passwordLabel);
        password.Children.Add(_passwordInput);

        _authResult = new TextBlock()
        {
            Text = ""
        };

        var register = new Button()
        {
            Content = "Register"
        };

        register.Click += (_, _) => MakeRequest(repository.Register);

        var login = new Button()
        {
            Content = "Login"
        };

        login.Click += (_, _) => MakeRequest(repository.Login);

        _view = new StackPanel();
        _view.Children.Add(username);
        _view.Children.Add(password);
        _view.Children.Add(register);
        _view.Children.Add(login);
        _view.Children.Add(_authResult);
    }

    public Control View()
    {
        return _view;
    }

    private void MakeRequest(Func<string, string, string> request)
    {
        bool missingFields = false;
        StringBuilder errorBuilder = new();

        if (_usernameInput.Text == null || _usernameInput.Text == string.Empty)
        {
            errorBuilder.Append("ERROR: Username required\n");
            missingFields = true;
        }

        if (_passwordInput.Text == null || _passwordInput.Text == string.Empty)
        {
            errorBuilder.Append("ERROR: Password required\n");
            missingFields = true;
        }

        if (missingFields)
        {
            _authResult.Text = errorBuilder.ToString();
            _authResult.Foreground = Brushes.Red;
            return;
        }

        string sessionToken;
        try
        {
            sessionToken = request(_usernameInput.Text!, _passwordInput.Text!);
        }
        catch (CimplicityBrowserException e)
        {
            _authResult.Text = e.ErrorDescription;
            _authResult.Foreground = Brushes.Red;
            return;
        }

        _authResult.Text = sessionToken;
        _authResult.Foreground = Brushes.Black;
    }
}