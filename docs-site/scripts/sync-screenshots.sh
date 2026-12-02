#!/usr/bin/env bash
# Convert screenshots in assets/screenshots/ to optimized WebP files under
# docs-site/docs/_assets/screenshots/ so Docusaurus versions them with releases.
set -euo pipefail

script_dir=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
docs_site_dir=$(cd "$script_dir/.." && pwd)
repo_root=$(cd "$docs_site_dir/.." && pwd)

src_dir="${SRC_DIR:-$repo_root/assets/screenshots}"
dst_dir="${DST_DIR:-$docs_site_dir/docs/_assets/screenshots}"
quality="${WEBP_QUALITY:-85}"
max_width="${WEBP_MAX_WIDTH:-1600}"
force=0
clean=0
include_placeholders=0

usage() {
  cat <<'EOF'
Usage: sync-screenshots.sh [options]

Convert PNG/JPG/JPEG/BMP/TIFF screenshots from assets/screenshots/ into
compressed WebP images under docs-site/docs/_assets/screenshots/ (preserving
subdirectories). Existing .webp files in the source directory are copied as-is.

Options:
  --src <dir>             Source screenshots directory (default: <repo>/assets/screenshots)
  --dst <dir>             Destination docs assets directory (default: <repo>/docs-site/docs/_assets/screenshots)
  --quality <0-100>       WebP quality (default: 85, or WEBP_QUALITY)
  --max-width <pixels>    Max image width; downscales wider images only (default: 1600, 0 = no resize, or WEBP_MAX_WIDTH)
  --force                 Re-encode even when destination .webp is newer than source
  --clean                 Remove .webp files in destination whose source no longer exists
  --include-placeholders  Also convert placeholder_* files (skipped by default)
  -h, --help              Show this help message

Supported encoders (auto-detected): cwebp (libwebp), ffmpeg, magick, convert.
Inside the solo docs Nix flake (docs-site/flake.nix), cwebp is provided automatically.
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --src)
      src_dir="$2"
      shift 2
      ;;
    --dst)
      dst_dir="$2"
      shift 2
      ;;
    --quality)
      quality="$2"
      shift 2
      ;;
    --max-width)
      max_width="$2"
      shift 2
      ;;
    --force)
      force=1
      shift
      ;;
    --clean)
      clean=1
      shift
      ;;
    --include-placeholders)
      include_placeholders=1
      shift
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      printf 'Unknown option: %s\n' "$1" >&2
      usage >&2
      exit 2
      ;;
  esac
done

if [[ ! -d "$src_dir" ]]; then
  printf 'Source directory not found: %s\n' "$src_dir" >&2
  exit 1
fi

encoder=""
if command -v cwebp >/dev/null 2>&1; then
  encoder="cwebp"
elif command -v ffmpeg >/dev/null 2>&1; then
  encoder="ffmpeg"
elif command -v magick >/dev/null 2>&1; then
  encoder="magick"
elif command -v convert >/dev/null 2>&1; then
  encoder="convert"
else
  printf 'No WebP encoder found. Install cwebp (libwebp), ffmpeg, or ImageMagick — or run via `nix run ./docs-site#sync-screenshots`.\n' >&2
  exit 1
fi

# Read pixel width for PNG/JPEG/BMP without external image libraries (returns 0 if unknown).
read_image_width() {
  local file="$1"
  if ! command -v python3 >/dev/null 2>&1; then
    echo 0
    return
  fi
  python3 - "$file" <<'PY'
import struct, sys

path = sys.argv[1]
try:
    with open(path, "rb") as f:
        header = f.read(32)
        if header.startswith(b"\x89PNG\r\n\x1a\n") and len(header) >= 24:
            print(struct.unpack(">I", header[16:20])[0])
            sys.exit(0)
        if header[:2] == b"BM" and len(header) >= 22:
            print(abs(struct.unpack("<i", header[18:22])[0]))
            sys.exit(0)
        if header[:2] == b"\xff\xd8":
            f.seek(2)
            while True:
                b = f.read(1)
                if not b:
                    break
                while b == b"\xff":
                    b = f.read(1)
                if not b:
                    break
                marker = b[0]
                if marker in (0xC0, 0xC1, 0xC2, 0xC3, 0xC5, 0xC6, 0xC7, 0xC9, 0xCA, 0xCB, 0xCD, 0xCE, 0xCF):
                    seg = f.read(7)
                    if len(seg) == 7:
                        print(struct.unpack(">H", seg[5:7])[0])
                        sys.exit(0)
                    break
                elif marker in (0xD8, 0xD9) or (0xD0 <= marker <= 0xD7):
                    continue
                else:
                    size_bytes = f.read(2)
                    if len(size_bytes) < 2:
                        break
                    seg_len = struct.unpack(">H", size_bytes)[0]
                    f.seek(max(0, seg_len - 2), 1)
except OSError:
    pass
print(0)
PY
}

convert_image() {
  local src="$1"
  local dst="$2"
  local width=0

  mkdir -p "$(dirname "$dst")"
  if [[ "$max_width" -gt 0 ]]; then
    width="$(read_image_width "$src")"
  fi

  case "$encoder" in
    cwebp)
      local args=(-q "$quality" -m 6 -mt -quiet)
      if [[ "$max_width" -gt 0 && "$width" -gt "$max_width" ]]; then
        args+=(-resize "$max_width" 0)
      fi
      cwebp "${args[@]}" "$src" -o "$dst"
      ;;
    ffmpeg)
      local vf_args=()
      if [[ "$max_width" -gt 0 ]]; then
        vf_args=(-vf "scale='min(${max_width},iw)':-2")
      fi
      ffmpeg -y -loglevel error -i "$src" "${vf_args[@]}" -c:v libwebp -quality "$quality" -compression_level 6 "$dst"
      ;;
    magick|convert)
      local resize_args=()
      if [[ "$max_width" -gt 0 ]]; then
        resize_args=(-resize "${max_width}x>")
      fi
      "$encoder" "$src" "${resize_args[@]}" -quality "$quality" "$dst"
      ;;
  esac
}

mkdir -p "$dst_dir"

declare -A expected_outputs=()
converted=0
copied=0
skipped=0
total_src_bytes=0
total_dst_bytes=0

while IFS= read -r -d '' src_file; do
  rel_path="${src_file#"$src_dir"/}"
  base_name="$(basename "$rel_path")"
  if [[ "$include_placeholders" -eq 0 && "$base_name" == placeholder_* ]]; then
    printf 'skip (placeholder): %s\n' "$rel_path"
    continue
  fi

  ext="${base_name##*.}"
  ext_lower="${ext,,}"
  rel_no_ext="${rel_path%.*}"
  dst_file="$dst_dir/${rel_no_ext}.webp"
  expected_outputs["$dst_file"]=1

  src_bytes=$(stat -c '%s' "$src_file")
  total_src_bytes=$((total_src_bytes + src_bytes))

  if [[ "$force" -eq 0 && -f "$dst_file" && "$dst_file" -nt "$src_file" ]]; then
    dst_bytes=$(stat -c '%s' "$dst_file")
    total_dst_bytes=$((total_dst_bytes + dst_bytes))
    skipped=$((skipped + 1))
    printf 'up-to-date: %s -> _assets/screenshots/%s.webp\n' "$rel_path" "$rel_no_ext"
    continue
  fi

  if [[ "$ext_lower" == "webp" ]]; then
    mkdir -p "$(dirname "$dst_file")"
    cp "$src_file" "$dst_file"
    copied=$((copied + 1))
  else
    convert_image "$src_file" "$dst_file"
    converted=$((converted + 1))
  fi

  dst_bytes=$(stat -c '%s' "$dst_file")
  total_dst_bytes=$((total_dst_bytes + dst_bytes))
  printf 'converted:  %s (%d KB) -> _assets/screenshots/%s.webp (%d KB)\n' \
    "$rel_path" $((src_bytes / 1024)) "$rel_no_ext" $((dst_bytes / 1024))
done < <(find "$src_dir" -type f \( \
  -iname '*.png' -o -iname '*.jpg' -o -iname '*.jpeg' \
  -o -iname '*.bmp' -o -iname '*.tif' -o -iname '*.tiff' -o -iname '*.webp' \
\) -print0 | sort -z)

removed=0
if [[ "$clean" -eq 1 && -d "$dst_dir" ]]; then
  while IFS= read -r -d '' existing_webp; do
    if [[ -z "${expected_outputs[$existing_webp]+x}" ]]; then
      rm -f "$existing_webp"
      removed=$((removed + 1))
      printf 'removed stale: %s\n' "${existing_webp#"$dst_dir"/}"
    fi
  done < <(find "$dst_dir" -type f -iname '*.webp' -print0)
fi

printf '\nDone (encoder=%s, quality=%s, max_width=%s): %d converted, %d copied, %d up-to-date, %d removed.\n' \
  "$encoder" "$quality" "$max_width" "$converted" "$copied" "$skipped" "$removed"
if [[ "$total_src_bytes" -gt 0 ]]; then
  printf 'Total size: %d KB -> %d KB\n' $((total_src_bytes / 1024)) $((total_dst_bytes / 1024))
fi
printf 'Embed from a doc in docs-site/docs/<section>/: ![Description](../_assets/screenshots/<name>.webp)\n'
