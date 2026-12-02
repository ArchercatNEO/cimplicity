{
  pkgs,
  capsules,
}:
let
  configurations = {
    "ffmpreg" = {
      "1.0.0" = {
        configuration = {

        };
        derivation = "fdusduiuhsdufds.drv";
      };
    };
  };

  # The final set of imported packages
  packages = builtins.mapAttrs mkConfiguration capsules;

  mkAttrs = name: metadata: {

  };

  mkConfiguration = version: manifest: {

  };
in

name:
{
  src,
  versions,
}:
let
  mkConfiguration =
    version: manifest:
    let
      #
      root = fetchFromGitHub {
        owner = "ArchercatNEO";
        repo = "cimplicity";
        rev = "awesome";
        hash = "sha256-AAAAA";
      };

      projectSrc = "${root}/tests/${name}/src";

      initialDependencies = {
        # TODO: add gcc, nix, bash, coreutils
        executables = { };
        libraries = { };
        local = { };
        dynamic = { };
      };

      foldDependencies =
        acc: dep:
        if builtins.hasAttr dep.name packages then
          let
            collection = builtins.getAttr dep.name packages;
            # TODO: need to iterate the collection to find the right version
            version = builtins.getAttr dep.version collection;
          in
          acc
          // {
            dynamic = acc.dynamic // {

            };
          }
        else if a then
          { }
        else
          { };
    in
    {
      inherit name version;
      # TODO: return from database
      description = "Awesome package";
      repository = src;
      inherit (manifest) features;

      src = projectSrc;
      dependencies = { };
    };
in
builtins.mapAttrs mkConfiguration versions
