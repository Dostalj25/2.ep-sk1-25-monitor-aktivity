#!/bin/bash
# Vytvoří distribuční buildy do složky build/:
#   build/windows/MonitorAktivity.exe                       – jeden soubor, Windows 10/11 x64
#   build/mac/Monitor aktivity (Apple Silicon|Intel).app    – aplikace pro macOS
#   build/*.zip                                             – archivy k poslání dalším lidem
# Všechny buildy jsou self-contained: příjemce nemusí mít nainstalovaný .NET.
# Spouštět na macOS (kvůli codesign a ditto).
set -euo pipefail
cd "$(dirname "$0")"

APP_NAME="Monitor aktivity"
BUNDLE_ID="cz.monitoraktivity.app"
VERSION="1.0.0"
OUT="build"
TMP="$OUT/.tmp"

rm -rf "$OUT"
mkdir -p "$OUT/windows" "$OUT/mac" "$TMP"

echo "==> Windows x64"
dotnet publish ActivityMonitor.csproj -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=none \
  -o "$TMP/win-x64"
cp "$TMP/win-x64/ActivityMonitor.exe" "$OUT/windows/MonitorAktivity.exe"

make_mac_app() { # $1 = RID, $2 = label
  local rid="$1" label="$2"
  local app="$OUT/mac/$APP_NAME ($label).app"
  echo "==> macOS $rid"
  dotnet publish ActivityMonitor.csproj -c Release -r "$rid" --self-contained true \
    -p:UseAppHost=true -p:DebugType=none -o "$TMP/$rid"

  mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
  cp -R "$TMP/$rid/." "$app/Contents/MacOS/"
  cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>$APP_NAME</string>
  <key>CFBundleDisplayName</key><string>$APP_NAME</string>
  <key>CFBundleIdentifier</key><string>$BUNDLE_ID</string>
  <key>CFBundleVersion</key><string>$VERSION</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>CFBundleExecutable</key><string>ActivityMonitor</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>LSApplicationCategoryType</key><string>public.app-category.utilities</string>
</dict>
</plist>
PLIST
  # Ad-hoc podpis: Apple Silicon nespustí nepodepsaný kód. Pro distribuci bez varování
  # Gatekeeperu je potřeba certifikát "Developer ID Application" + notarizace.
  codesign --force --deep --sign - "$app"
  codesign --verify --deep --strict "$app"
  # ditto zachová symlinky a podpis; obyčejný zip by .app poškodil
  ditto -c -k --keepParent "$app" "$OUT/MonitorAktivity-macOS-${label// /}.zip"
}

make_mac_app osx-arm64 "Apple Silicon"
make_mac_app osx-x64 "Intel"

(cd "$OUT/windows" && zip -q -9 "../MonitorAktivity-Windows-x64.zip" MonitorAktivity.exe)
rm -rf "$TMP"

cat > "$OUT/NAVOD.txt" <<'TXT'
MONITOR AKTIVITY – instalace
============================
Nic dalšího (ani .NET) není potřeba instalovat.

WINDOWS 10/11 (64bit)
  Spusťte MonitorAktivity.exe.
  Pokud se objeví modré okno „Systém Windows ochránil váš počítač“ (SmartScreen),
  klikněte na „Další informace“ → „Přesto spustit“. Aplikace není podepsaná certifikátem.
  První spuštění trvá pár sekund (rozbalují se knihovny).

macOS 12 a novější
  Mac s čipem M1/M2/M3/M4…  → „Monitor aktivity (Apple Silicon).app“
  Mac s procesorem Intel    → „Monitor aktivity (Intel).app“
  (Zjistíte v  → O tomto Macu → Čip / Procesor.)

  1. Rozbalte zip a přetáhněte aplikaci do složky Aplikace.
  2. Při prvním spuštění macOS hlásí, že aplikaci nelze ověřit. Klikněte „Hotovo“,
     otevřete Nastavení systému → Soukromí a zabezpečení, sjeďte dolů a klikněte
     „Přesto otevřít“ (Open Anyway), potvrďte heslem.
     Alternativa v Terminálu:
       xattr -dr com.apple.quarantine "/Applications/Monitor aktivity (Apple Silicon).app"

Omezení: bez práv správce nejde ukončovat procesy jiných uživatelů/systému.
TXT

echo
echo "Hotovo:"
find "$OUT" -maxdepth 2 \( -name "*.exe" -o -name "*.app" -o -name "*.zip" -o -name "*.txt" \) -print0 \
  | xargs -0 du -sh
