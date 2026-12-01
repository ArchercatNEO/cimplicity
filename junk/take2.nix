# Embedded fetchers
{
  lib,
  mkDerivation,
  fetchFromGitHub
}:
# The repository of other packages
findDependency:
# The package metadata
{
  pname,
  version,
  src,
  hash,
  features,
  dependencies,
}: let
  listsIntersect = lhs: rhs: lhs
    |> builtins.any (left: builtins.elem rhs);
  
  listsSubset = lhs: rhs: rhs
    |> builtins.all (right: builtins.elem lhs);
  
  listEmptyOrIntersect = lhs: rhs:
    builtins.length lhs == 0 || listsIntersect lhs rhs;
    
  url = fetchFromGitHub {
    uss = "jjj";
    hash = hash;
  };
  
  # The features the package needs to be compiled with
in enabledFeatures: let
    assertFeatures = lib.throwIfNot (listsSubset features enabledFeatures);

    qualifyDependency = dependency: let
      qualifiedDependency = findDependency dependency.name dependency.version;
    in dependency.features
      |> lib.filterAttrs (name: value: listEmptyOrIntersect value enabledFeatures)
      |> lib.mapAttrsToList (name: value: value)
      |> qualifiedDependency
      |> builtins.listToAttrs (value: {
        inherit (value) name;
        inherit value;
      });

    fullyQualifiedDependencies = dependencies
      |> builtins.filter (dependency: listsIntersect dependency.optionals enabledFeatures)
      |> builtins.map qualifyDependency;
  in builtins.seq assertFeatures mkDerivation {
    inherit pname version;

    src = url;
    featues = enabledFeatures;
    dependencies = fullyQualifiedDependencies;
  }