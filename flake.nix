{
  description = "A simple C/C++ buildsystem";

  nixConfig = {
    experimental-features = [
      "flakes"
      "nix-command"

      "ca-derivations"
      "dynamic-derivations"
      "git-hashing"

      "pipe-operators"
    ];
  };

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
  in {
    lib = import "${self}/src/cimplicity_api/lib.nix" (pkgs // {inherit self;} );

    devShells."x86_64-linux".default = pkgs.mkShell {
      name = "cimplicity";

      packages = [
        dotnet
        pkgs.nuget-to-json
        pkgs.nixVersions.latest
      ];
    };

    packages."x86_64-linux" = {
      cimplicity = pkgs.callPackage "${self}/src/cimplicity_internal/package.nix" {
        inherit self;
      };

      default = self.lib.mkDerivation {
        pname = "ffmpeg";
        version = "1.0.0";
        src = "${self}/tests/headers";
      };
    };
  };
}
