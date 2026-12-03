#!/usr/bin/env bash
set -euo pipefail

project="$(cd "$(dirname "$0")/.." && pwd)"
version="$(awk '/^m_EditorVersion:/ {print $2; exit}' "$project/ProjectSettings/ProjectVersion.txt")"
unity="${BAGGAGE_UNITY:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
logs="$project/Logs/Baggage"
mkdir -p "$logs"
common=(-batchmode -projectPath "$project")

case "${1:-}" in
    validate)
        "$unity" "${common[@]}" -nographics -quit -executeMethod Baggage.Editor.QuestEnvironment.Validate -logFile "$logs/validate.log"
        ;;
    generate)
        "$unity" "${common[@]}" -nographics -quit -executeMethod Baggage.Editor.BeamLabBuilder.GenerateTerminal -logFile "$logs/generate.log"
        ;;
    preview)
        "$unity" "${common[@]}" -quit -executeMethod Baggage.Editor.BeamLabBuilder.PreviewTerminal -logFile "$logs/preview.log"
        ;;
    test)
        export BAGGAGE_PERF_CSV="${BAGGAGE_PERF_CSV:-$logs/performance-editor.csv}"
        for mode in EditMode PlayMode; do
            "$unity" "${common[@]}" -nographics -runTests -testPlatform "$mode" -testFilter 'Baggage.Tests' \
                -testResults "$logs/$mode.xml" -logFile "$logs/$mode.log"
        done
        ;;
    apk)
        "$unity" "${common[@]}" -nographics -quit -buildTarget Android -executeMethod Baggage.Editor.BeamLabBuilder.BuildTerminalQuest -logFile "$logs/apk.log"
        ;;
    *)
        echo "Usage: $0 {validate|generate|preview|test|apk}" >&2
        exit 2
        ;;
esac
