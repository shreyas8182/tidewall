#!/bin/zsh
# Runs one static editor method in batch mode and prints only what matters.
# Usage, from the project root: Tools/unity-method.sh Tidewall.Editor.WorldBuilder.Build
export UNITY_NO_BANNER=1 UNITY_NON_INTERACTIVE=1 UNITY_NO_PAGER=1 UNITY_NO_CLOUD=1
log="$PWD/Logs/method.log"; mkdir -p Logs; rm -f "$log"
~/.unity/bin/unity run . --timeout ${2:-240} --log-file "$log" --no-tail -- -executeMethod "$1" > Logs/method-cli.txt 2>&1
code=$?
grep -E "error CS|Shader error|Exception|^Error|world built" "$log" | sort -u | head -25
echo "exit $code"; exit $code
