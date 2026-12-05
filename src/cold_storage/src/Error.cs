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

public class ColdStorageException(HttpStatusCode errorCode, string errorDescription) : Exception
{
    public HttpStatusCode ErrorCode { get; set; } = errorCode;
    public string ErrorDescription { get; set; } = errorDescription;
}
