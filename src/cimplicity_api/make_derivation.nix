{
  cimplicity,
  gcc,
  nix,
  ...
}:
{
  pname,
  version,
  src,
  runtimeDependencies,
}: derivation {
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

    nix = nix.outPath;
    
    # Needed for gcc $file -o $out
    gcc.out = gcc.outPath;
    gcc.drv = gcc.drvPath;

    dependencies = runtimeDependencies;
  };

  __structuredAttrs = true;
  __contentAddressed = true;

  outputHashMode = "text";
  outputHashAlgo = "sha256";

  requiredSystemFeatures = [
    "recursive-nix"
  ];
}