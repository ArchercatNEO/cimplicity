{
  self,
  lib,
  bash,
  cimplicity,
  coreutils,
  rsync,
  writeScript,
  ...
}:
{
  mkDerivation = {
    pname,
    version,
    src
  }: let
    # Executing cimplicity does not compile anything.
    # Instead it generates 2 derivations, "generate" and "out".
    # "generate" is a derivation with a dynamic number of outputs (one for each file).
    # "out" is also a derivation, with a number of inputs equal to the outputs of "generate".
    # Therefore since "out" is itself a derivation we need `outputOf`.
    configure = derivation {
      name = "${pname}-${version}-configure";

      system = "x86_64-linux"; #TODO: make dynamic

      builder = "${cimplicity}/bin/cimplicity";
      args = [ src ];

      outputs = [
        "drv"
        "generate"
        "out"
      ];

      __structuredAttrs = true;
      __contentAddressed = true;

      outputHashMode = "text";
      outputHashAlgo = "sha256";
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

    # TODO: implement env/args wrapper
    out = builtins.outputOf (builtins.unsafeDiscardOutputDependency configure) "out";
  in writeScript "${pname}.sh" ''
      ${out}/bin/cimplicity
    '';
}