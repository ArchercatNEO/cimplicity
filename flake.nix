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
      pkgs.dotnetCorePackages.dotnet_10.sdk
      pkgs.dotnetCorePackages.dotnet_9.sdk
      pkgs.dotnetCorePackages.dotnet_8.sdk
    ];

    lib = pkgs.callPackage "${self}/src/cimplicity_api/lib.nix" ({
      inherit self;
    } // packages);

    packages = {
      cimplicity = pkgs.callPackage "${self}/src/cimplicity_internal/package.nix" {
        inherit self;
      };

      ffmpreg = lib.mkDerivation {
        pname = "ffmpreg";
        version = "1.0.0";
        src = "${self}/tests/ffmpreg";
      };
    };

    configuration = lib.makeConfiguration {
      src = "${self}/tests/ffmpreg";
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
      ];

      env = {
        NIX_PARAMETERS = (pkgs.writers.writeJSON "configuration.json" configuration).outPath;
      };
    };
  };
}
