#!/usr/bin/env bash
# Frees disk space by deleting git-ignored files that Unity, the IDE or the tools regenerate on their own.
#
#   Tools/clean_project.sh                 full clean: Library, Temp, Logs, IDE project files, test results ...
#   Tools/clean_project.sh --light         build caches only (Library/Bee etc.): no re-import, reopens fast
#   Tools/clean_project.sh --builds        also delete Builds/ (APK/AAB: rebuild to get them back)
#   Tools/clean_project.sh --user-settings also delete UserSettings/ (editor layout and per-user preferences)
#   Tools/clean_project.sh -n              dry run: only list what would be deleted
#   Tools/clean_project.sh -y              do not ask for confirmation
#
# Never touched (git-ignored but NOT regenerated): Assets/google-services.json and the files made from it,
# keystores (*.jks, *.keystore), Assets/Firebase/Plugins/x86_64 (comes from the Firebase .unitypackage),
# .vscode/ and .idea/.
#
# Close the Unity editor first. The next open after a full clean re-imports every asset and re-downloads the
# packages into Library/PackageCache (needs internet; takes several minutes). The first Android build after any
# clean recompiles IL2CPP and re-runs Gradle, so it is slower than usual.

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

mode=full
dry_run=0
assume_yes=0
with_builds=0
with_user_settings=0

usage() { awk 'NR == 1 { next } /^#/ { sub(/^# ?/, ""); print; next } { exit }' "$0"; }

for arg in "$@"; do
    case "$arg" in
        --light) mode=light ;;
        --builds) with_builds=1 ;;
        --user-settings) with_user_settings=1 ;;
        -n|--dry-run) dry_run=1 ;;
        -y|--yes) assume_yes=1 ;;
        -h|--help) usage; exit 0 ;;
        *) echo "Unknown option: $arg" >&2; usage >&2; exit 2 ;;
    esac
done

# --- Safety checks -------------------------------------------------------------------------------------------------
if [ ! -f ProjectSettings/ProjectVersion.txt ] || [ ! -d Assets ]; then
    echo "Not a Unity project root: $ROOT" >&2
    exit 1
fi

unity_open=0
if [ -f Temp/UnityLockfile ] && command -v lsof >/dev/null 2>&1 && lsof Temp/UnityLockfile >/dev/null 2>&1; then
    unity_open=1
fi
# Unity Hub starts the editor with "-projectPath <dir>"; match this project's path in any running Unity process.
if ps -axo args= | grep -i "Unity.app/Contents/MacOS/Unity" | grep -v grep | grep -qiF -- "$ROOT"; then
    unity_open=1
fi
if [ "$unity_open" -eq 1 ] && [ "$dry_run" -eq 0 ]; then
    echo "The Unity editor has this project open. Close it, then run the script again." >&2
    exit 1
fi

# --- What to delete (paths relative to the project root) ---------------------------------------------------------
candidates=()
if [ "$mode" = light ]; then
    # Build and compiler caches only; the asset import cache stays, so the editor opens without a re-import.
    candidates+=(Library/Bee Library/Il2cppBuildCache Library/BurstCache Library/BuildHistory Library/Search
                 Temp Logs .utmp .gradle)
else
    candidates+=(Library Temp Obj obj Logs MemoryCaptures TestResults build .utmp .gradle .vs)
    # IDE project files at the root; Unity writes them again on open (or via Preferences > External Tools).
    for f in ./*.csproj ./*.sln ./*.slnx ./*.suo ./*.user ./*.pidb ./*.booproj; do
        [ -e "$f" ] && candidates+=("${f#./}")
    done
fi
[ "$with_builds" -eq 1 ] && candidates+=(Builds)
[ "$with_user_settings" -eq 1 ] && candidates+=(UserSettings)

# Finder litter, anywhere in the project except Library (already covered) and .git.
while IFS= read -r f; do candidates+=("${f#./}"); done < <(
    find . -name .DS_Store -not -path './.git/*' -not -path './Library/*' 2>/dev/null)

# Keep only paths that exist and that git ignores: a tracked file is never deleted, whatever the list says.
targets=()
total_kb=0
for p in "${candidates[@]}"; do
    [ -e "$p" ] || continue
    inside=0
    for t in ${targets[@]+"${targets[@]}"}; do
        case "$p" in "$t"/*) inside=1 ;; esac
    done
    [ "$inside" -eq 1 ] && continue # already deleted with its parent folder
    probe="$p"; [ -d "$p" ] && probe="$p/"
    if ! git check-ignore -q -- "$probe" 2>/dev/null; then
        echo "Skipping $p (not git-ignored)" >&2
        continue
    fi
    kb=$(du -sk -- "$p" 2>/dev/null | awk '{print $1}')
    targets+=("$p")
    total_kb=$((total_kb + ${kb:-0}))
done

human() { awk -v kb="$1" 'BEGIN { if (kb >= 1048576) printf "%.1f GB", kb/1048576; else if (kb >= 1024) printf "%.1f MB", kb/1024; else printf "%d KB", kb }'; }

if [ "${#targets[@]}" -eq 0 ]; then
    echo "Nothing to clean."
    exit 0
fi

echo "Project: $ROOT"
echo "Mode:    $mode$([ "$with_builds" -eq 1 ] && echo ' + builds')$([ "$with_user_settings" -eq 1 ] && echo ' + user settings')"
echo
for p in "${targets[@]}"; do
    printf '  %10s  %s\n' "$(human "$(du -sk -- "$p" 2>/dev/null | awk '{print $1}')")" "$p"
done
echo
echo "Total: $(human "$total_kb")"

if [ "$dry_run" -eq 1 ]; then
    echo "(dry run: nothing deleted)"
    exit 0
fi

if [ "$assume_yes" -eq 0 ]; then
    printf 'Delete these? [y/N] '
    read -r answer
    case "$answer" in y|Y|yes|YES) ;; *) echo "Cancelled."; exit 0 ;; esac
fi

for p in "${targets[@]}"; do
    rm -rf -- "$ROOT/$p"
done
echo "Freed about $(human "$total_kb"). Unity regenerates the rest the next time you open the project."
