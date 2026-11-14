{
  cimplicity,
  gcc,
  nixVersions,
  ...
}:
{
  pname,
  version,
  src,
  features,
  dependencies,
}:
let
  expandBinary = type: pkg: {
    drvPath = pkg.drvPath;
    binPath = (if pkg ? "bin" then
      pkg.bin.outPath
      else pkg.outPath
    ) + "/bin";
    inherit type;
  };
  
  expandLibrary = name: pkg: {
    drvPath = pkg.drvPath;
    libPath = (if pkg ? "lib" then
      pkg.lib.outPath
      else pkg.outPath
    ) + "/lib";
    includePath = pkg.dev.outPath + "/include";
    type = "library";
  };
  
  nixDrv = expandBinary "nix" nixVersions.latest;
  gccDrv = expandBinary "compiler" gcc;

  libraries = dependencies
      |> builtins.mapAttrs expandLibrary;

in derivation {
  # Executing cimplicity does not compile anything.
  # It adds one .drv per source file to the nix store
  # (using recursive-nix) and writes the final link
  # step to $out
  name = "${pname}-${version}-configure.drv";

  system = "x86_64-linux"; #TODO: make dynamic

  builder = "${cimplicity}/bin/cimplicity";
  args = [ src ];

  outputs = [
    "out"
  ];

  configuration = {
    name = pname;
    inherit src;

    inherit features;
    
    dependencies = {
      inherit libraries;
      executables = {
        nix = nixDrv;
        gcc = gccDrv;
      };
    };
  };

  __structuredAttrs = true;
  __contentAddressed = true;

  outputHashMode = "text";
  outputHashAlgo = "sha256";

  requiredSystemFeatures = [
    "recursive-nix"
  ];
}