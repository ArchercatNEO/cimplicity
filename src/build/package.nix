{
  self,
  buildDotnetModule,
  dotnetCorePackages
}: buildDotnetModule {
  pname = "cimplicity";
  version = "0.1";

  src = "${self}/src/build/src";
  projectFile = "${self}/src/build/src/CimplicityInternal.csproj";
  nugetDeps = "${self}/src/build/nuget.json";

  dotnet-sdk = dotnetCorePackages.sdk_10_0;
  dotnet-runtime = dotnetCorePackages.runtime_10_0;

  dotnetFlags = [
    "--artifacts-path"
    "$out"
  ];
}