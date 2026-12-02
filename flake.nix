{
  description = "A cimple C/C++ buildsystem";

  inputs = {
    nixpkgs.url = "github:nixos/nixpkgs/nixos-unstable";
    treefmt-nix.url = "github:numtide/treefmt-nix";

    cold-storage = {
      flake = false;
      url = "http://localhost:8080/packages/c";
    };
  };

  outputs =
    {
      self,
      nixpkgs,
      treefmt-nix,
      cold-storage,
    }:
    let
      system = "x86_64-linux";

      pkgs = import nixpkgs {
        inherit system;
      };

      treefmt = treefmt-nix.lib.evalModule pkgs "${self}/treefmt.nix";

      dotnet = pkgs.dotnetCorePackages.combinePackages [
        pkgs.dotnetCorePackages.dotnet_10.sdk
        pkgs.dotnetCorePackages.dotnet_9.sdk
        pkgs.dotnetCorePackages.dotnet_8.sdk
      ];

      nativeDeps = [
        pkgs.fontconfig
        pkgs.icu
        pkgs.libxkbcommon
        pkgs.wayland
      ];

      cimplicity = pkgs.callPackage "${self}/src/build/package.nix" {
        inherit self;
      };

      lib = {
        findDependencyWith = import "${self}/src/nix/findDependencyWith.nix";

        findDependency = self.lib.findDependencyWith {
          nixpkgs = pkgs;
          crates = { }; # TODO: import from database
        };

        importProjectsWith = import "${self}/src/nix/importProjectsWith.nix" {
          inherit (pkgs) lib nixVersions coreutils;
          gcc = pkgs.stdenv.cc;
          bash = pkgs.stdenv.shellPackage;
        };

        importProjects = self.lib.importProjectsWith self.lib.findDependency;

        monolith = import "${self}/src/nix/monolith.nix" {
          inherit pkgs cimplicity;
          capsules = pkgs.lib.importJSON cold-storage;
        };

        mkAttrs = import "${self}/src/nix/mkAttrs.nix" {
          inherit (pkgs.writers) writeJSON;
        };

        mkPackages = import "${self}/src/nix/mkPackages.nix" {
          inherit cimplicity;
          inherit (pkgs) symlinkJoin;
        };
      };

      configurations = lib.monolith [
        "${self}/tests/dav4d"
        "${self}/tests/ffmgreg"
        "${self}/tests/z264"
      ];

      structuredAttrs = lib.mkAttrs {
        root = self;
        inherit configurations;
      };

      packages =
        (lib.mkPackages {
          root = self;
          inherit configurations;
        })
        // {
          inherit cimplicity;
        };
    in
    {
      inherit lib;

      formatter.${system} = treefmt.config.build.wrapper;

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
