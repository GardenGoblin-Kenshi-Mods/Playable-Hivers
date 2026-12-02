{
  description = "Playable Hivers — solo Nix flake for local Docusaurus documentation development";

  inputs = {
    nixpkgs.url = "github:NixOS/nixpkgs/nixos-unstable";
  };

  outputs =
    {
      nixpkgs,
      ...
    }:
    let
      supportedSystems = [
        "x86_64-linux"
        "aarch64-linux"
        "x86_64-darwin"
        "aarch64-darwin"
      ];
      forAllSystems = nixpkgs.lib.genAttrs supportedSystems;
    in
    {
      devShells = forAllSystems (
        system:
        let
          pkgs = import nixpkgs { inherit system; };
          docsShell = pkgs.mkShell {
            name = "playable-hivers-docs";
            packages = [
              pkgs.libwebp
              pkgs.nodejs_22
              pkgs.python3
            ];
            shellHook = ''
              printf 'Playable Hivers docs shell (Node %s, npm %s, cwebp ready)\n' "$(node -v)" "$(npm -v)"
              printf 'Run: npm ci && npm run start (or npm run sync-screenshots)\n'
            '';
          };
        in
        {
          default = docsShell;
          docs = docsShell;
        }
      );

      apps = forAllSystems (
        system:
        let
          pkgs = import nixpkgs { inherit system; };
          docsLauncher = pkgs.writeShellApplication {
            name = "playable-hivers-docs";
            runtimeInputs = [ pkgs.nodejs_22 ];
            text = ''
              set -euo pipefail
              if [[ -f "package.json" && -f "docusaurus.config.ts" ]]; then
                site_dir="$PWD"
              elif [[ -f "docs-site/package.json" && -f "docs-site/docusaurus.config.ts" ]]; then
                site_dir="$PWD/docs-site"
              else
                printf 'Run this from the repository root or docs-site/ directory.\n' >&2
                exit 1
              fi
              cd "$site_dir"
              if [[ ! -d node_modules ]]; then
                npm ci
              fi
              exec npm run start -- "$@"
            '';
          };
          launcherApp = {
            type = "app";
            program = "${docsLauncher}/bin/playable-hivers-docs";
          };
          syncScreenshots = pkgs.writeShellApplication {
            name = "playable-hivers-sync-screenshots";
            runtimeInputs = [
              pkgs.coreutils
              pkgs.findutils
              pkgs.libwebp
              pkgs.python3
            ];
            text = ''
              set -euo pipefail
              if [[ -x "scripts/sync-screenshots.sh" ]]; then
                exec bash scripts/sync-screenshots.sh "$@"
              elif [[ -x "docs-site/scripts/sync-screenshots.sh" ]]; then
                exec bash docs-site/scripts/sync-screenshots.sh "$@"
              else
                printf 'Run this from the Playable-Hivers repository root or docs-site/ directory.\n' >&2
                exit 1
              fi
            '';
          };
          syncScreenshotsApp = {
            type = "app";
            program = "${syncScreenshots}/bin/playable-hivers-sync-screenshots";
          };
        in
        {
          default = launcherApp;
          docs = launcherApp;
          sync-screenshots = syncScreenshotsApp;
        }
      );
    };
}
