{
  self,
  buildDotnetModule,
  dotnetCorePackages,
}:
buildDotnetModule {
  pname = "cold-storage";
  version = "0.1";

  src = "${self}/src/cold_storage/src";
  projectFile = "${self}/src/cold_storage/src/ColdStorage.csproj";
  nugetDeps = "${self}/src/cold_storage/nuget.json";

  dotnet-sdk = dotnetCorePackages.sdk_10_0;
  dotnet-runtime = dotnetCorePackages.runtime_10_0;

  dotnetFlags = [
    "--artifacts-path"
    "$out"
  ];
}
