{
  cimplicity
}:
{
  root,
  configurations
}: let
  # TODO: precompile all local dependencies
  mkDerivation = name: configuration: let 
    configure = derivation {
      # Executing cimplicity does not compile anything.
      # It adds one .drv per source file to the nix store
      # (using recursive-nix) and writes the final link
      # step to $out
      name = "${configuration.name}-${configuration.version}.drv";

      system = "x86_64-linux"; #TODO: make dynamic

      builder = "${cimplicity}/bin/cimplicity";
      args = [ 
        "--package"
        "${configuration.name}"
      ];

      outputs = [
        "out"
      ];

      inherit root;
      packages = configurations;

      __structuredAttrs = true;
      __contentAddressed = true;

      outputHashMode = "text";
      outputHashAlgo = "sha256";

      requiredSystemFeatures = [
        "recursive-nix"
      ];
    };
  in builtins.outputOf configure.outPath "out";

in builtins.mapAttrs mkDerivation configurations