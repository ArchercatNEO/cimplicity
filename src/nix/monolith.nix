# The best file
{
  pkgs,
  capsules,
  cimplicity,
}:
projects:
let
  # The final set of imported packages
  packages = builtins.mapAttrs mkAttrs capsules;
  #packages = {
  #  "ffmgreg" = {
  #    "1.0.0" = {
  #      configuration = {

  #      };
  #      derivation = "/nix/store/<hash>-ffmgreg.drv.drv";
  #    };
  #  };
  #};

  localProjects =
    projects
    |> builtins.map (
      path:
      let
        manifest = import (path + "/package.nix");
      in
      manifest.pname
    );

  extractVersion =
    range: versions:
    let
      strictnessChar = builtins.elemAt range 0;
      strictness =
        if strictnessChar == "=" then
          {
            allowMinor = false;
            allowPatch = false;
          }
        else if strictnessChar == "~" then
          {
            allowMinor = false;
            allowPatch = true;
          }
        else if strictnessChar == "^" then
          {
            allowMinor = true;
            allowPatch = true;
          }
        else
          builtins.trace "WARN: missing strictness" {
            allowMinor = true;
            allowPatch = true;
          };

      allowedVersions = builtins.splitVersion (builtins.substring 1 (-1) range);
      allowedMajor = builtins.elemAt allowedVersions 0;
      allowedMinor = builtins.elemAt allowedVersions 1;
      allowedPatch = builtins.elemAt allowedVersions 2;

      versionArray = pkgs.lib.mapAttrsToList (
        name: value:
        value
        // {
          version = name;
        }
      ) versions;

      foldVersions =
        acc: curr:
        let
          bestVersion = builtins.splitVersion acc.version;
          bestMajor = builtins.elemAt bestVersion 0;
          bestMinor = builtins.elemAt bestVersion 1;
          bestPatch = builtins.elemAt bestVersion 2;

          nextVersion = builtins.splitVersion curr.version;
          nextMajor = builtins.elemAt nextVersion 0;
          nextMinor = builtins.elemAt nextVersion 1;
          nextPatch = builtins.elemAt nextVersion 2;

          betterMajor = nextMajor == allowedMajor;
          betterMinor =
            if strictness.allowMinor then
              nextMinor >= (pkgs.lib.max allowedMinor bestMinor)
            else
              nextMinor == allowedMinor;
          betterPatch =
            if strictness.allowedPatch then
              nextPatch >= (pkgs.lib.max allowedPatch bestPatch)
            else
              nextPatch == allowedPatch;
        in
        if betterMajor || betterMinor || betterPatch then curr else acc;
    in
    builtins.foldl' foldVersions (builtins.head versionArray) versionArray;

  expandLibrary = pkg: {
    drvPath = pkg.drvPath;
    libPath = (if pkg ? "lib" then pkg.lib.outPath else pkg.outPath) + "/lib";
    includePath = pkg.dev.outPath + "/include";
    type = "library";
  };

  expandBinary = type: pkg: {
    drvPath = pkg.drvPath;
    binPath = (if pkg ? "bin" then pkg.bin.outPath else pkg.outPath) + "/bin";
    inherit type;
  };

  nixDrv = (expandBinary "nix" pkgs.nixVersions.latest) // {
    version = "2.36.0";
    optionals = [ ];
    features = { };
  };

  gccDrv = (expandBinary "compiler" pkgs.gcc) // {
    version = "16.2.0";
    optionals = [ ];
    features = { };
  };

  bashDrv = (expandBinary "shell" pkgs.bash) // {
    version = "5.3.20";
    optionals = [ ];
    features = { };
  };

  coreutilsDrv = (expandBinary "build" pkgs.coreutils) // {
    version = "9.12.0";
    optionals = [ ];
    features = { };
  };

  initialDependencies = {
    executables = {
      nix = nixDrv;
      gcc = gccDrv;
      bash = bashDrv;
      coreutils = coreutilsDrv;
    };
    libraries = { };
    local = { };
    dynamic = { };
  };

  foldDependencies =
    acc: dep:
    if builtins.elem dep.name localProjects then
      acc
      // {
        local = acc.local // {
          "${dep.name}" = dep;
        };
      }
    else if builtins.hasAttr dep.name packages then
      let
        collection = builtins.getAttr dep.name packages;
        version = extractVersion dep.version collection;
      in
      acc
      // {
        dynamic = acc.dynamic // {
          "${dep.name}" = dep // {
            drvPath = version.drv.drvPath;
          };
        };
      }
    else if builtins.hasAttr dep.name pkgs then
      let
        # TODO: assert the package version is correct
        package = builtins.getAttr dep.name pkgs;
        extraAttrs = expandLibrary package;
      in
      acc
      // {
        libraries = acc.libraries // {
          "${dep.name}" = dep // extraAttrs;
        };
      }
    else
      builtins.trace "ERROR: dependency ${dep.name} not found." acc;

  mkAttrs =
    name: metadata:
    let
      mkConfiguration =
        version: manifest:
        let
          # TODO: do better.
          root = pkgs.fetchFromGitHub {
            owner = "ArchercatNEO";
            repo = "cimplicity";
            rev = "master";
            hash = "sha256-YiK5MtQHmo8xSjg36YvzUoEIv9js4BOZ8LWweDykizk=";
          };

          projectSrc = "${root}/tests/${name}/src";

          configuration = {
            inherit name version;
            # TODO: return from database
            description = "Awesome package";
            repository = metadata.src;
            inherit (manifest) features;

            src = projectSrc;
            dependencies = builtins.foldl' foldDependencies initialDependencies manifest.dependencies;
          };

          drv = derivation {
            name = "${configuration.name}-${configuration.version}.drv";

            system = "x86_64-linux"; # TODO: make dynamic

            builder = "${cimplicity}/bin/cimplicity";
            args = [
              "--package"
              "${configuration.name}"
            ];

            outputs = [
              "out"
            ];

            inherit root;
            packages = {
              "${configuration.name}" = configuration;
            };

            __structuredAttrs = true;
            __contentAddressed = true;

            outputHashMode = "text";
            outputHashAlgo = "sha256";

            requiredSystemFeatures = [
              "recursive-nix"
            ];
          };
        in
        {
          inherit drv;
          configuration = builtins.trace configuration configuration;
        };

    in
    builtins.mapAttrs mkConfiguration metadata.versions;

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

  mkProject =
    root:
    let
      manifest = import (root + "/package.nix");
      src = root + "/src";

      description = manifest.description or null;
      repository = manifest.repository or null;
      features = manifest.features or [ ];

      dependencies =
        (manifest.dependencies or { })
        |> pkgs.lib.mapAttrsToList normaliseDep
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
        inherit (manifest) version rev;

        name = manifest.pname;
      };
    };
in
builtins.map mkProject projects |> builtins.foldl' (acc: el: acc // el) { }
