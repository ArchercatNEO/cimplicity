{
  nixpkgs,
  crates,
}:
name:
version: let
    # TODO asserts things about the version
  in if builtins.hasAttr name crates then builtins.getAttr name crates
  else features: builtins.getAttr name nixpkgs
