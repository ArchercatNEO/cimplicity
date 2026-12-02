{
  lib,
  bash,
  coreutils,
  gcc,
  nixVersions,
}:
findDependency: paths:
let
  expandBinary = type: pkg: {
    drvPath = pkg.drvPath;
    binPath = (if pkg ? "bin" then pkg.bin.outPath else pkg.outPath) + "/bin";
    inherit type;
  };

  nixDrv = (expandBinary "nix" nixVersions.latest) // {
    version = "2.36.0";
    optionals = [ ];
    features = { };
  };

  gccDrv = (expandBinary "compiler" gcc) // {
    version = "16.2.0";
    optionals = [ ];
    features = { };
  };

  bashDrv = (expandBinary "shell" bash) // {
    version = "5.3.20";
    optionals = [ ];
    features = { };
  };

  coreutilsDrv = (expandBinary "build" coreutils) // {
    version = "9.12.0";
    optionals = [ ];
    features = { };
  };

  expandLibrary = pkg: {
    drvPath = pkg.drvPath;
    libPath = (if pkg ? "lib" then pkg.lib.outPath else pkg.outPath) + "/lib";
    includePath = pkg.dev.outPath + "/include";
    type = "library";
  };

  localProjects =
    paths
    |> builtins.map (
      path:
      let
        manifest = import (path + "/package.nix");
      in
      manifest.pname
    );

  # TODO: find a way to not depend on gcc/nix.
  initialDependencies = {
    executables = {
      nix = nixDrv;
      gcc = gccDrv;
      bash = bashDrv;
      coreutils = coreutilsDrv;
    };

    libraries = { };
    local = { };
  };

  normaliseDep =
    name: package:
    if builtins.typeOf package == "string" then
      {
        inherit name;
        version = package;
      }
    else
      package
      // {
        inherit name;
      };

  foldDependencies =
    acc: el:
    if builtins.elem el.name localProjects then
      acc
      // {
        local = acc.local // {
          "${el.name}" = el;
        };
      }
    else
      let
        enabledFeatures =
          if el ? "features" then
            # TODO: assumes that all features are enabled.
            lib.mapAttrsToList (name: value: name)
          else
            [ ];

        functor = findDependency el.name el.version;
        drv = functor enabledFeatures;
        extraAttrs = expandLibrary drv;
      in
      acc {
        libraries = acc.libraries // {
          "${el.name}" = el // extraAttrs;
        };
      };

  importProject =
    root:
    let
      manifest = import (root + "/package.nix");
      src = root + "/src";

      description = manifest.description or null;
      repository = manifest.repository or null;
      features = manifest.features or [ ];

      dependencies =
        (manifest.dependencies or { })
        |> lib.mapAttrsToList normaliseDep
        |> builtins.foldl' foldDependencies initialDependencies;
    in
    {
      "${manifest.pname}" = {
        inherit
          src
          description
          repository
          features
          dependencies
          ;
        inherit (manifest) version;

        name = manifest.pname;
      };
    };

in
if builtins.typeOf paths == "string" then
  importProject paths
else
  builtins.map importProject paths |> builtins.foldl' (acc: el: acc // el) { }
