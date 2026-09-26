{
  nixVersions,
  gcc,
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

in {
   name = pname;
   inherit version src;

   inherit features;
   
   dependencies = {
     inherit libraries;
     executables = {
       nix = nixDrv;
       gcc = gccDrv;
     };
   };
}