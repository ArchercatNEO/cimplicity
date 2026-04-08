{
  self,
  buildDotnetModule,
  dotnetCorePackages
}: buildDotnetModule {
  pname = "cimplicity";
  version = "0.1";

  src = "${self}/src/cimplicity_internal/src";
  projectFile = "${self}/src/cimplicity_internal/src/CimplicityInternal.csproj";
  nugetDeps = "${self}/src/cimplicity_internal/nuget.json";

  dotnet-sdk = dotnetCorePackages.sdk_10_0;
  dotnet-runtime = dotnetCorePackages.runtime_10_0;

  dotnetFlags = [
    "--artifacts-path"
    "$out"
  ];
}