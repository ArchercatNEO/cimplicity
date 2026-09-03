{
  cimplicity,
  gcc,
  nix,
  ...
}:
pkgs: path:
let
  manifest = import (path + "/package.nix");
  
  expandDependency = name: value: let
      pkg = builtins.getAttr name pkgs;
    in assert pkg.version == value; {
      drvPath = pkg.drvPath;
      libPath = pkg.outPath + "/lib";
      includePath = pkg.dev.outPath + "/include";
    };
in derivation {
  # Executing cimplicity does not compile anything.
  # It adds one .drv per source file to the nix store
  # (using recursive-nix) and writes the final link
  # step to $out
  name = "${manifest.pname}-${manifest.version}-configure.drv";

  system = "x86_64-linux"; #TODO: make dynamic

  builder = "${cimplicity}/bin/cimplicity";
  args = [ (path + "/src") ];

  outputs = [
    "out"
  ];

  configuration = {
    name = manifest.pname;
    src = path + "/src";

    nix = nix.outPath;
    
    # Needed for gcc $file -o $out
    gcc.out = gcc.outPath;
    gcc.drv = gcc.drvPath;

    dependencies = manifest.runtimeDependencies
      |> builtins.mapAttrs expandDependency;
  };

  __structuredAttrs = true;
  __contentAddressed = true;

  outputHashMode = "text";
  outputHashAlgo = "sha256";

  requiredSystemFeatures = [
    "recursive-nix"
  ];
}