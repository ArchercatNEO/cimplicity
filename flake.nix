{
  description = "A cimple C/C++ buildsystem";

  inputs = {
    nixpkgs.url = "github:nixos/nixpkgs/nixos-unstable";
  };

  outputs = { self, nixpkgs }: let
    system = "x86_64-linux";
    
    pkgs = import nixpkgs {
      inherit system;
    };

    dotnet = pkgs.dotnetCorePackages.combinePackages [
      pkgs.dotnetCorePackages.dotnet_10_0_4xx.sdk
      pkgs.dotnetCorePackages.dotnet_9.sdk
      pkgs.dotnetCorePackages.dotnet_8.sdk
    ];

    nativeDeps = [
      pkgs.fontconfig
      pkgs.icu
      pkgs.libxkbcommon
      pkgs.wayland
    ];

    lib = {
      findDependencyWith = import "${self}/src/nix/findDependencyWith.nix";

      findDependency = self.lib.findDependencyWith {
        nixpkgs = pkgs;
        crates = {}; # TODO: import from database
      };

      importPackage = import "${self}/src/nix/importPackage.nix" {
        inherit self;
        inherit (self.lib) findDependencyWith mkDerivation;
        inherit (pkgs) fetchFromGitHub;
      };

      importProjectsWith = import "${self}/src/nix/importProjectsWith.nix" {
        inherit self;
        inherit (self.lib) mkConfiguration;
      };

      importProjects = self.lib.importProjectsWith self.lib.findDependency;

      mkAttrs = import "${self}/src/nix/mkAttrs.nix" {
        inherit (pkgs.writers) writeJSON;
      };

      mkConfiguration = import "${self}/src/nix/mkConfiguration.nix" {
        inherit self;
        inherit (self.packages) cimplicity;
        inherit (pkgs) gcc nixVersions;
      };

      mkDerivation = import "${self}/src/nix/mkDerivation.nix" {
        inherit self;
        inherit (self.packages) cimplicity;
        inherit (pkgs) gcc nixVersions;
      };

      # TODO: implement
      mkPackages = configurations: {

      };
    };

    configurations = lib.importProjects [
      "${self}/tests/ffmpreg"
    ];

    structuredAttrs = lib.mkAttrs {
      root = self;
      inherit configurations;
    };

    packages = (lib.mkPackages configurations) // {
      cimplicity = pkgs.callPackage "${self}/src/cimplicity_internal/package.nix" {
        inherit self;
      };
    };
  in {
    inherit lib;

    packages."${system}" = packages;

    devShells."${system}".default = pkgs.mkShell {
      name = "cimplicity";

      packages = [
        dotnet
        pkgs.nuget-to-json
        pkgs.nixVersions.latest
        pkgs.sqlite
        pkgs.sqlitebrowser
      ];

      env = {
        NIX_ATTRS_LOCAL_JSON_FILE = structuredAttrs;

        DOTNET_ROOT = (dotnet.outPath + "/share/dotnet");
        LD_LIBRARY_PATH = pkgs.lib.makeLibraryPath nativeDeps;
      };
    };
  };
}
