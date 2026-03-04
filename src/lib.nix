{
  self,
  lib,
  bash,
  coreutils,
  rsync,
  ...
}:
{
  mkDerivation = {
    pname,
    version,
    src
  }: {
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

      outputHashMode = "nar"; #TODO: git
      outputHashAlgo = "sha256";
    };
  };
}