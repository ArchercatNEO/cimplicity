# TODO: how much do I care about embedding fetchers?
{
  fetchFromGitHub,
  mkDerivation,
  ...
}:
# The repository of Fn(List<String>) -> Drv
pkgs:
{
  pname,
  version,
  url,
  hash,
  features,
  dependencies,
}:
let
  expandDependency =
    {
      name,
      version,
      optional,
      features,
      ...
    }:
    {
      # TODO: use version string
      name = name;
      optional = optional;
      features = features;
      drv = pkgs.getAttr name;
    };

  # A list of ????
  partialDependencies = builtins.map expandDependency dependencies;

  # TODO not the correct way
  src = fetchFromGitHub {
    inherit url hash;
  };

  functionArgs =
    features
    |> builtins.map (feature: {
      name = feature;
      value = false;
    })
    |> builtins.listToAttrs;

  functor =
    self: args:
    let
      # TODO: filter optional dependencies
      # TODO: call with enabled features
      fullyQualifiedDependencies =
        partialDependencies
        |> builtins.filter (dependency: true)
        |> builtins.map (dependency: {
          name = dependency.name;
          value = dependency.drv [ "sadoidasoiahsd" ];
        })
        |> builtins.listToAttrs;
    in
    mkDerivation {
      inherit pname version src;

      # TODO: still not correct
      features = args;

      dependencies = fullyQualifiedDependencies;
    };
in
{
  __functionArgs = functionArgs;
  __functor = functor;
}
