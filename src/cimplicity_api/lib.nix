{
  self,
  lib,
  bash,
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
    # "configure" does not actually compile anything.
    # It will generate one .drv per src file and one .drv for the final link.
    # Since "out" is not actually a binary (it is a .drv) we need to use `outputOf`.
    configure = derivation {
      name = "${pname}-${version}-configure";

      system = "x86_64-linux"; #TODO: make dynamic

      builder = "cimplicity"; # TODO: package cimplicity
      args = [ src ];

      __structuredAttrs = true;
      __contentAddressed = true;

      outputHashMode = "nar";
      outputHashAlgo = "sha256"; # TODO blake3?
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
    out = builtins.outputOf configure "out";
  in writeScript "something.sh" ''
      ${out}/bin/cimplicity
    '';
}