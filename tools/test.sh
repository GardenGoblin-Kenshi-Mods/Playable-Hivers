#!/usr/bin/env bash
set -euo pipefail

mod_root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
factory_root=$(cd "$mod_root/../.." 2>/dev/null && pwd || true)

# Auto-load Factory .env when checked out inside the Factory superproject (without overwriting caller env).
if [[ -n "$factory_root" && -f "$factory_root/.env" ]]; then
    while IFS= read -r line || [[ -n "$line" ]]; do
        line=${line%$'\r'}
        [[ "$line" =~ ^[[:space:]]*($|#) ]] && continue
        line=${line#export }
        if [[ "$line" =~ ^[[:space:]]*([A-Za-z_][A-Za-z0-9_]*)=(.*)$ ]]; then
            key=${BASH_REMATCH[1]}
            val=${BASH_REMATCH[2]}
            val=${val#"${val%%[![:space:]]*}"}
            val=${val%"${val##*[![:space:]]}"}
            if [[ ${#val} -ge 2 ]]; then
                if [[ ( "${val:0:1}" == '"' && "${val: -1}" == '"' ) || ( "${val:0:1}" == "'" && "${val: -1}" == "'" ) ]]; then
                    val=${val:1:${#val}-2}
                fi
            fi
            if [[ -z "${!key:-}" ]]; then
                export "$key=$val"
            fi
        fi
    done < "$factory_root/.env"
fi

if [[ -z "${MEITOU_CLIENT_ROOT:-}" && -n "$factory_root" && -d "$factory_root/MeitouClient/src" ]]; then
    export MEITOU_CLIENT_ROOT="$factory_root/MeitouClient"
fi

mode="default"
only_multiplayer=0
user_args=()
has_config=0
user_filter=""

set_mode() {
    local requested="$1"
    if [[ "$mode" != "default" && "$mode" != "$requested" ]]; then
        printf 'Error: conflicting test mode flags (--%s and --%s).\n\n' "$mode" "$requested" >&2
        usage >&2
        exit 2
    fi
    mode="$requested"
}

usage() {
    cat <<'EOF'
Usage: tools/test.sh [--workshop | --require-workshop | --offline] [dotnet test args...]

Runs the mod's local xUnit test suite. When a Compatibility/workshop-compat-manifest.json
file is present, optional Steam Workshop compatibility tests auto-detect installed mods via
Meitou's GameInstall.Locate() and ModList.Discover() with no manual filter flags.

Options:
  --workshop          Run only [Trait("Category", "WorkshopCompat")] tests with
                      MEITOU_REQUIRE_WORKSHOP_TESTS=1 (fails if Steam Workshop is inaccessible)
  --require-workshop  Run the entire test suite with MEITOU_REQUIRE_WORKSHOP_TESTS=1
  --offline           Exclude WorkshopCompat tests for fast offline TDD loops
  --mp, --multiplayer Run only [Trait("Category", "Multiplayer")] tests (composes with --offline/--workshop)
  -h, --help          Show this help message
EOF
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --workshop)
            set_mode "workshop"
            shift
            ;;
        --require-workshop)
            set_mode "require-workshop"
            shift
            ;;
        --offline)
            set_mode "offline"
            shift
            ;;
        --mp|--multiplayer)
            only_multiplayer=1
            shift
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        -c|--configuration)
            has_config=1
            user_args+=("$1")
            if [[ $# -ge 2 ]]; then
                user_args+=("$2")
                shift 2
            else
                shift
            fi
            ;;
        -c=*|--configuration=*)
            has_config=1
            user_args+=("$1")
            shift
            ;;
        --filter)
            if [[ $# -lt 2 ]]; then
                printf 'Error: --filter requires a filter expression.\n' >&2
                exit 2
            fi
            if [[ -n "$user_filter" ]]; then
                user_filter="($user_filter)&($2)"
            else
                user_filter="$2"
            fi
            shift 2
            ;;
        --filter=*)
            filter_val="${1#--filter=}"
            if [[ -n "$user_filter" ]]; then
                user_filter="($user_filter)&($filter_val)"
            else
                user_filter="$filter_val"
            fi
            shift
            ;;
        *)
            user_args+=("$1")
            shift
            ;;
    esac
done

: "${MEITOU_CLIENT_ROOT:?Set MEITOU_CLIENT_ROOT to the MeitouClient checkout.}"

test_project="$mod_root/tests/PlayableHivers.Tests/PlayableHivers.Tests.csproj"
compat_manifest="$mod_root/tests/PlayableHivers.Tests/Compatibility/workshop-compat-manifest.json"

detect_workshop_dir() {
    local candidate
    for candidate in "${KENSHI_WORKSHOP_DIR:-}" "${KENSHI_WORKSHOP_PATH:-}"; do
        if [[ -n "$candidate" && -d "$candidate" ]]; then
            printf '%s\n' "$candidate"
            return 0
        fi
    done
    if [[ -n "${KENSHI_PATH:-}" ]]; then
        candidate=$(cd "$KENSHI_PATH/../.." 2>/dev/null && printf '%s/workshop/content/233860' "$PWD" || true)
        if [[ -n "$candidate" && -d "$candidate" ]]; then
            printf '%s\n' "$candidate"
            return 0
        fi
    fi
    for candidate in \
        "${HOME:-}/.local/share/Steam/steamapps/workshop/content/233860" \
        "${HOME:-}/.steam/steam/steamapps/workshop/content/233860"; do
        if [[ -d "$candidate" ]]; then
            printf '%s\n' "$candidate"
            return 0
        fi
    done
    return 1
}

if [[ -f "$compat_manifest" && "$mode" != "offline" ]]; then
    workshop_dir=$(detect_workshop_dir || true)
    if [[ -n "$workshop_dir" ]]; then
        item_count=$(find "$workshop_dir" -mindepth 1 -maxdepth 1 \( -type d -o -type l \) 2>/dev/null | wc -l | tr -d ' ')
        printf '[workshop-compat] manifest=%s workshop_dir=%s (%s item dirs)\n' \
            "Compatibility/workshop-compat-manifest.json" "$workshop_dir" "$item_count"
        if [[ "$item_count" -eq 0 && -n "${KENSHI_PATH:-}" ]]; then
            printf '[workshop-compat] WARN: workshop directory is empty; if running in a sandbox, re-run with host Steam access.\n' >&2
        fi
    elif [[ -n "${KENSHI_PATH:-}" ]]; then
        printf '[workshop-compat] WARN: KENSHI_PATH=%s is set but Steam Workshop dir is unreadable/missing; WorkshopCompat tests will skip unless run with host Steam access.\n' \
            "$KENSHI_PATH" >&2
    fi
fi

dotnet_args=("$test_project")
if [[ $has_config -eq 0 ]]; then
    dotnet_args+=(-c Release)
fi
dotnet_args+=(-m:1 "-p:MeitouClientRoot=$MEITOU_CLIENT_ROOT")

combined_filter=""
case "$mode" in
    workshop)
        export MEITOU_REQUIRE_WORKSHOP_TESTS=1
        if [[ -n "$user_filter" ]]; then
            combined_filter="(Category=WorkshopCompat)&($user_filter)"
        else
            combined_filter="Category=WorkshopCompat"
        fi
        ;;
    require-workshop)
        export MEITOU_REQUIRE_WORKSHOP_TESTS=1
        combined_filter="$user_filter"
        ;;
    offline)
        if [[ -n "$user_filter" ]]; then
            combined_filter="(Category!=WorkshopCompat)&($user_filter)"
        else
            combined_filter="Category!=WorkshopCompat"
        fi
        ;;
    *)
        combined_filter="$user_filter"
        ;;
esac

if [[ $only_multiplayer -eq 1 ]]; then
    if [[ -n "$combined_filter" ]]; then
        combined_filter="($combined_filter)&(Category=Multiplayer)"
    else
        combined_filter="Category=Multiplayer"
    fi
fi

if [[ -n "$combined_filter" ]]; then
    dotnet_args+=(--filter "$combined_filter")
fi

dotnet test "${dotnet_args[@]}" "${user_args[@]}"
