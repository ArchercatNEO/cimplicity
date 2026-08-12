{
  self,
  lib,
  bash,
  cimplicity,
  coreutils,
  gcc,
  nix,
  rsync,
  ...
}: let
  # TODO: bikeshed name
  makeConfiguration = { src }: {
    name = "ffmpreg"; # TODO parametrise
    inherit src;

    nix = nix.outPath;
    
    # Needed for gcc $file -o $out
    gcc.out = gcc.outPath;
    gcc.drv = gcc.drvPath;
  };

  mkDerivation = {
    pname,
    version,
    src
  }: let
    # Executing cimplicity does not compile anything.
    # It adds one .drv per source file to the nix store
    # (using recursive-nix) and writes the final link
    # step to $out
    configure = derivation {
      name = "${pname}-${version}-configure.drv";

      system = "x86_64-linux"; #TODO: make dynamic

      builder = "${cimplicity}/bin/cimplicity";
      args = [ src ];

      outputs = [
        "out"
      ];

      configuration = makeConfiguration {
        inherit src;
      };

      __structuredAttrs = true;
      __contentAddressed = true;

      outputHashMode = "text";
      outputHashAlgo = "sha256";

      requiredSystemFeatures = [
        "recursive-nix"
      ];
    };

    # TODO: should this be a separate derivation or a part of "configure"?
    dev = derivation {
      inherit pname version;
      name = "${pname}-${version}-dev";

      system = "x86_64-linux"; #TODO: make dynamic

      builder = "${bash}/bin/bash";
      args = [ "${self}/src/builder_dev.sh" ];

      PATH = lib.makeBinPath [
        coreutils
        rsync
      ];

      inherit src;
      
      __structuredAttrs = true;
      __contentAddressed = true;

      outputHashMode = "git";
      outputHashAlgo = "sha1"; # TODO: sha256 (blocked by git hashing)
    };
  in builtins.outputOf (builtins.unsafeDiscardOutputDependency configure) "out";
in
{
  inherit makeConfiguration mkDerivation;
}