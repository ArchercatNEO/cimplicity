namespace Cimplicity.Browser;

public class CimplicityBrowserException : Exception
{
    public string ErrorDescription { get; set; }

    public CimplicityBrowserException(string errorDescription)
    {
        ErrorDescription = errorDescription;
    }

    public CimplicityBrowserException(Exception innerException) : base(innerException.Message, innerException)
    {
    }
}