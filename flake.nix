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
      pkgs.dotnetCorePackages.dotnet_11.sdk
      pkgs.dotnetCorePackages.dotnet_9.sdk
    ];

    packages = {
      cimplicity = pkgs.callPackage "${self}/src/cimplicity_internal/package.nix" {
        inherit self;
      };
    };

    lib = pkgs.callPackage "${self}/src/cimplicity_api/lib.nix" ({
      inherit self;
    } // packages);
  in {
    inherit lib packages;

    devShells."${system}".default = pkgs.mkShell {
      name = "cimplicity";

      packages = [
        dotnet
        pkgs.nuget-to-json
        pkgs.nixVersions.latest
      ];
    };
  };
}
