#!/usr/bin/env bash
set -euo pipefail

: "${KENSHI_PATH:?Set KENSHI_PATH to the Kenshi install.}"

stage_suffix="-dev"
while [[ $# -gt 0 ]]; do
    case "$1" in
        --canonical)
            stage_suffix=""
            shift
            ;;
        -h|--help)
            cat <<'EOF'
Usage: tools/stage.sh [--canonical]

Stages out/PlayableHivers into $KENSHI_PATH/mods/ as PlayableHivers-dev by default
so it coexists side-by-side with a Steam Workshop subscription of the same mod
(meitou.json "id" stays canonical for save, settings, and dependency continuity).

Options:
  --canonical  Stage under the unsuffixed PlayableHivers name instead of PlayableHivers-dev
  -h, --help   Show this help message
EOF
            exit 0
            ;;
        *)
            printf 'Unknown option: %s\n' "$1" >&2
            exit 2
            ;;
    esac
done

mod_root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
package_name="PlayableHivers"
package="$mod_root/out/$package_name"
staged_name="${package_name}${stage_suffix}"
staged_package="$mod_root/out/$staged_name"
staging="$mod_root/out/staging"
target="$KENSHI_PATH/mods/$staged_name"

if [[ ! -f "$package/${package_name}.mod" || ! -f "$package/meitou.json" || ! -f "$package/${package_name}.dll" ]]; then
    printf 'Package is incomplete. Run ./tools/package.sh first.\n' >&2
    exit 1
fi

if [[ -e "$target" && ! -L "$target" ]]; then
    printf 'Refusing to replace existing non-symlink path: %s\n' "$target" >&2
    exit 1
fi

if [[ -L "$target" && "$(readlink -m "$target")" != "$(readlink -m "$staged_package")" ]]; then
    printf 'Refusing to replace symlink owned by another staging path: %s\n' "$target" >&2
    exit 1
fi

if [[ "$staged_name" != "$package_name" ]]; then
    rm -rf "$staged_package"
    cp -R "$package" "$staged_package"
    mv "$staged_package/${package_name}.mod" "$staged_package/${staged_name}.mod"
    if [[ -f "$staged_package/RE_Kenshi.json" ]]; then
        tmp_rekenshi="$staged_package/RE_Kenshi.json.tmp"
        sed 's|\$(modroot \\"'"${package_name}"'\\")|$(modroot \\"'"${staged_name}"'\\")|g' \
            "$staged_package/RE_Kenshi.json" > "$tmp_rekenshi"
        mv "$tmp_rekenshi" "$staged_package/RE_Kenshi.json"
    fi
fi

# Clean up the opposite Factory-owned symlink (canonical vs -dev) if present so
# Steam Workshop is not left shadowed (never touches non-symlinks or foreign links).
if [[ "$staged_name" != "$package_name" ]]; then
    other_target="$KENSHI_PATH/mods/$package_name"
    other_expected="$package"
else
    other_target="$KENSHI_PATH/mods/${package_name}-dev"
    other_expected="$mod_root/out/${package_name}-dev"
fi
if [[ -L "$other_target" && "$(readlink -m "$other_target")" == "$(readlink -m "$other_expected")" ]]; then
    rm -- "$other_target"
fi

mkdir -p "$KENSHI_PATH/mods" "$staging"
# Only symlink this package. Optional Workshop QueenRetexture.mod stays a load-order
# name (Steam Workshop / existing mods folder) — do not softlink it here.
ln -sfn "$staged_package" "$target"
printf 'QueenRetexture.mod\n%s.mod\n' "$staged_name" > "$staging/mods.cfg"
printf 'Staged %s\n' "$target"
printf 'Load order: %s\n' "$staging/mods.cfg"
printf 'Optional/Recommended (no softlink): QueenRetexture.mod (load-order-independent with %s.mod)\n' "$staged_name"
cat "$staging/mods.cfg"
