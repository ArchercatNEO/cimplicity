{
  cimplicity,
  symlinkJoin,
}:
{
  root,
  configurations,
}:
let
  packages = builtins.mapAttrs mkDerivation configurations;
  wrappers = builtins.mapAttrs mkWrapper packages;

  mapDependendency =
    name: value:
    let
      package = builtins.getAttr name packages;
    in
    value
    // {
      drvPath = package.drvPath;
    };

  mkWrapper =
    name: value:
    symlinkJoin {
      inherit name;
      paths = [
        (builtins.outputOf value.outPath "out")
        (builtins.outputOf value.outPath "dev")
      ];
    };

  mkDerivation =
    name: configuration:
    let
      newConf = configuration // {
        dependencies = configuration.dependencies // {
          local = { };
          dynamic =
            configuration.dependencies.dynamic
            // (configuration.dependencies.local |> builtins.mapAttrs mapDependendency);
        };
      };

      configure = derivation {
        # Executing cimplicity does not compile anything.
        # It adds one .drv per source file to the nix store
        # (using recursive-nix) and writes the final link
        # step to $out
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
          "${configuration.name}" = newConf;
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
    configure;
in
wrappers
