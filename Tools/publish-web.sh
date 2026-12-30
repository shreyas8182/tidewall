#!/bin/zsh
# Puts the web build in Builds/web-check on the local gh-pages branch, ready for GitHub Pages. It uploads nothing.
# Each build is one commit on top of the last, so a plain push works. Run from the project root, after Tools/build-web.sh.
set -e
[ -f Builds/web-check/Build/web-check.wasm.unityweb ] || { echo "No web build. Run Tools/build-web.sh first."; exit 1; }
export GIT_INDEX_FILE="$PWD/.git/pages-index"
rm -f "$GIT_INDEX_FILE"
touch Builds/web-check/.nojekyll
git --work-tree="$PWD/Builds/web-check" add -Af .
commit=$(git commit-tree "$(git write-tree)" -p gh-pages -m "Web build of $(git rev-parse --short HEAD)")
rm -f "$GIT_INDEX_FILE"
git update-ref refs/heads/gh-pages "$commit"
git ls-tree -r -l gh-pages
