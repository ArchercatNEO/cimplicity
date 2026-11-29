{
  lib,
  gcc,
  nixVersions
}:
findDependency:
paths:
let
  expandBinary = type: pkg: {
    drvPath = pkg.drvPath;
    binPath = (if pkg ? "bin" then
      pkg.bin.outPath
      else pkg.outPath
    ) + "/bin";
    inherit type;
  };

  nixDrv = (expandBinary "nix" nixVersions.latest) // {
    version = "2.36.0";
    optionals = [];
    features = {};
  };
  
  gccDrv = (expandBinary "compiler" gcc) // {
    version = "16.2.0";
    optionals = [];
    features = {};
  };
  
  expandLibrary = pkg: {
    drvPath = pkg.drvPath;
    libPath = (if pkg ? "lib" then
      pkg.lib.outPath
      else pkg.outPath
    ) + "/lib";
    includePath = pkg.dev.outPath + "/include";
    type = "library";
  };

  importProject = root: let
    manifest = import (root + "/package.nix");
    src = root + "/src";

    description = manifest.description or null;
    repository = manifest.repository or null;
    features = manifest.features or [];

    callDependency = name: package: let
      version = if builtins.typeOf package == "string" then package
        else package.version;

      enabledFeatures = if package ? "features" then
        # TODO: assumes that all features are enabled.
        lib.mapAttrsToList (name: value: name)
        else [];

      functor = findDependency name version;
      drv = functor enabledFeatures;
      extraAttrs = expandLibrary drv;
    in package // extraAttrs;

    libraries = (manifest.dependencies or {})
      |> builtins.mapAttrs callDependency;

  in {
    "${manifest.pname}" = {
      inherit src description repository features;
      inherit (manifest) version;
      
      name = manifest.pname;

      dependencies = {
        libraries = libraries;
        executables = {
          nix = nixDrv;
          gcc = gccDrv;
        };
      };
    };
  };
  

in if builtins.typeOf paths == "string" then importProject paths
else builtins.map importProject paths
|> builtins.foldl' (acc: el: acc // el) {}
