#!/bin/bash
set -o pipefail
cd /app

dotnet --info
echo '--- installed runtimes ---'
ls /usr/lib/dotnet/shared/Microsoft.NETCore.App

if ! ls /usr/lib/dotnet/shared/Microsoft.NETCore.App | grep -q '^10\.'; then
    echo 'FAIL: the image has no .NET 10 runtime, so it does not reproduce #239'
    exit 1
fi

echo '--- restore ---'
dotnet restore Issue239.csproj || exit $?

echo '--- build ---'
LOG=$(mktemp)
dotnet build Issue239.csproj --no-restore -c Debug 2>&1 | tee "$LOG"
BUILD_RC=${PIPESTATUS[0]}

# CS8032 is a warning, so the build can succeed without running any analyzer or generator of the SDK.
if grep -q 'warning CS8032' "$LOG"; then
    echo "FAIL: $(grep -c 'warning CS8032' "$LOG") CS8032 warnings: SDK analyzers could not be loaded"
    exit 1
fi
if grep -q 'warning CS8784' "$LOG"; then
    echo "FAIL: $(grep -c 'warning CS8784' "$LOG") CS8784 warnings: SDK source generators failed to initialize"
    exit 1
fi
if [ $BUILD_RC -ne 0 ]; then echo 'BUILD FAILED'; exit $BUILD_RC; fi

echo '--- run ---'
OUT=$(dotnet run --no-build --project Issue239.csproj 2>&1)
echo "$OUT"
if ! echo "$OUT" | grep -q 'Match: 42'; then
    echo 'FAIL: expected output missing (the GeneratedRegex source generator did not emit code)'
    exit 1
fi

echo 'OK: Issue239SourceBuiltSdk11 scenario passed'
