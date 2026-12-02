{
  self,
  buildDotnetModule,
  dotnetCorePackages,
}:
buildDotnetModule {
  pname = "cimplicity";
  version = "0.1";

  src = "${self}/src/build/src";
  projectFile = "${self}/src/build/src/Cimplicity.Build.csproj";
  nugetDeps = "${self}/src/build/nuget.json";

  dotnet-sdk = dotnetCorePackages.dotnet_10.sdk;
  dotnet-runtime = dotnetCorePackages.dotnet_10.runtime;

  dotnetFlags = [
    "--artifacts-path"
    "$out"
  ];
}
