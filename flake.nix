{
  description = "Release packages that install the published Native AOT archive";

  inputs.nixpkgs.url = "github:NixOS/nixpkgs/nixos-unstable";

  outputs =
    { self, nixpkgs }:
    let
      # The package name comes from the release identity; `smtool package nix` renders the recipe from the same file.
      identity = builtins.fromJSON (builtins.readFile ./packaging/identity.json);
      name = "${identity.package}-bin";
      recipe = ./packaging/nixpkgs/package.nix;
      # The systems the recipe has a release archive for.
      systems = (nixpkgs.legacyPackages.x86_64-linux.callPackage recipe { }).meta.platforms;
      forSystems = build: nixpkgs.lib.genAttrs systems (system: build nixpkgs.legacyPackages.${system});
    in
    {
      packages = forSystems (pkgs: {
        ${name} = pkgs.callPackage recipe { };
        default = self.packages.${pkgs.stdenv.hostPlatform.system}.${name};
      });
    };
}
