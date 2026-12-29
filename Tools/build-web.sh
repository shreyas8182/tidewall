#!/bin/zsh
# Builds the web version into Builds/web-check. Run from the project root.
export UNITY_NO_BANNER=1 UNITY_NON_INTERACTIVE=1 UNITY_NO_PAGER=1 UNITY_NO_CLOUD=1
~/.unity/bin/unity build --target WebGL --execute-method Tidewall.Editor.WebBuild.Build -o "$PWD/Builds/web-check" --log-file "$PWD/Logs/web.log" --no-tail --timeout 2400 --no-provenance --allow-dirty-build . > Logs/web-cli.txt 2>&1
code=$?; grep -E "error CS|Shader error|BuildFailed" Logs/web.log | sort -u | head; echo "build exit $code"; exit $code
