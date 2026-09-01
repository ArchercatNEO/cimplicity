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

    lib = {
      mkDerivation = pkgs.callPackage "${self}/src/cimplicity_api/make_derivation.nix" ({
        inherit self;
      } // packages);
    };

    ffmpreg = lib.mkDerivation {
      pname = "ffmpreg";
      version = "1.0.0";
      src = "${self}/tests/ffmpreg";

      runtimeDependencies = {
        dav1d = {
          drvPath = pkgs.dav1d.drvPath;
          libPath = pkgs.dav1d.outPath + "/lib";
          includePath = pkgs.dav1d.dev.outPath + "/include";
        };
      };
    };

    packages = {
      cimplicity = pkgs.callPackage "${self}/src/cimplicity_internal/package.nix" {
        inherit self;
      };

      ffmpreg = builtins.outputOf (builtins.unsafeDiscardOutputDependency ffmpreg) "out";
    };

    structuredAttrs = builtins.toJSON {
      inherit system;
      
      outputs = {
        out = "./artifacts";
        obj = "./artifacts/obj/ffmpreg";
        bin = "./artifacts/bin/ffmpreg";
      };

      configuration = ffmpreg.configuration;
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
        NIX_ATTRS_LOCAL_JSON_FILE = (pkgs.writeTextFile {
          name = "structuredAttrs.json";
          text = structuredAttrs;
        }).outPath;
      };
    };
  };
}
