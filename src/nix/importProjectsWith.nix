{
  mkConfiguration,
  ...
}:
findDependency:
paths:
let
  importProject = root: let
    manifest = import (root + "/package.nix");
    src = root + "/src";

    features = manifest.features or [];
    
    callDependency = name: value: let
      data = builtins.getAttr name manifest.dependencies;
    in value (data.features or []);

    dependencies = (manifest.dependencies or {})
      |> builtins.mapAttrs findDependency
      |> builtins.mapAttrs callDependency;
    
    configuration = mkConfiguration {
      inherit (manifest) pname version;
      inherit src features dependencies;
    };
  in {
    "${manifest.pname}" = configuration;
  };
  

in if builtins.typeOf paths == "string" then importProject paths
else builtins.map importProject paths
|> builtins.foldl' (acc: el: acc // el) {}
