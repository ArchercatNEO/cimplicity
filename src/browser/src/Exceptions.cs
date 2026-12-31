namespace Cimplicity.Browser;

public class CimplicityBrowserException : Exception
{
    public CimplicityBrowserException(string message) : base(message)
    {
    }

    public CimplicityBrowserException(Exception innerException) : base(innerException.Message, innerException)
    {
    }
}