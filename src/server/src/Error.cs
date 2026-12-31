using System.Net;

namespace Cimplicity.Server;

public enum Error
{
    Ok,
    NoSuchUser,
    NoSuchPackage,
    NoSuchPackageVersion,
    NoSuchDependency,
    NoSuchFeature,
    MissingDependency,
}

public class ColdStorageException : Exception
{
    public HttpStatusCode ErrorCode { get; set; }
    public string ErrorDescription { get; set; }

    public ColdStorageException(HttpStatusCode errorCode, string errorDescription)
    {
        ErrorCode = errorCode;
        ErrorDescription = errorDescription;
    }

    public ColdStorageException(HttpStatusCode errorCode, string errorDescription, Exception inner) : base(errorDescription, inner)
    {
        ErrorCode = errorCode;
        ErrorDescription = errorDescription;
    }
}
