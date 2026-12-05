#!/usr/bin/env bash
# ios-testflight.sh - export de release de iOS, archive firmado y subida a App Store Connect (TestFlight), fase M5a de
# docs/dev/traspaso/mac-testflight.md. Solo en la Mac, sin ningun Editor de Unity abierto en la carpeta. Nunca envia a
# revision ni publica: eso lo hace el duenyo en App Store Connect.
#
# Uso (desde la raiz del repositorio):
#   AF_RELEASE_APPLICATION_ID=<bundle id> AF_IOS_TEAM_ID=<team id> \
#     bash scripts/ios-testflight.sh --version 1.2.2 --build 1 [--upload] [--skip-unity] [--unity <ruta>]
#
#   --version     CFBundleShortVersionString (la de Android, MAYOR.MENOR.PARCHE)
#   --build       CFBundleVersion: mayor que el de la ultima subida
#   --upload      sube a App Store Connect (destination: upload); sin el, solo deja el .ipa en Builds/iOS/export
#   --skip-unity  reutiliza el proyecto ya exportado en Builds/iOS/XcodeRelease
#   --unity       ruta del Editor (por defecto, el 6000.3.25f1 del Hub)
#   --self-test   prueba las ramas de error de los argumentos y sale
#
# El bundle id definitivo solo vive en AF_RELEASE_APPLICATION_ID (regla dura 6) y el equipo en AF_IOS_TEAM_ID. La firma es la
# automatica de Xcode con la sesion del duenyo (Xcode > Settings > Accounts); sin clave .p8. Si Xcode pide credenciales, las pone
# el duenyo.
#
# Codigos de salida:
#   0  OK (exportado, archivado y, con --upload, subido)
#   2  argumentos o entorno invalidos
#   4  fallo el export de Unity (lee Logs/build-ios-release.log)
#   5  fallo xcodebuild archive (Logs/ios-archive.log)
#   6  fallo xcodebuild -exportArchive o la subida (Logs/ios-export.log)
set -uo pipefail

UNITY="/Applications/Unity/Hub/Editor/6000.3.25f1/Unity.app/Contents/MacOS/Unity"
VERSION=""
BUILD=""
UPLOAD=0
SKIP_UNITY=0

usage() { sed -n '2,30p' "$0" | sed 's/^# \{0,1\}//'; }

parse() {
  while [ $# -gt 0 ]; do
    case "$1" in
      --version) VERSION="${2:-}"; shift 2 || return 2 ;;
      --build) BUILD="${2:-}"; shift 2 || return 2 ;;
      --upload) UPLOAD=1; shift ;;
      --skip-unity) SKIP_UNITY=1; shift ;;
      --unity) UNITY="${2:-}"; shift 2 || return 2 ;;
      -h|--help) usage; exit 0 ;;
      *) echo "ios-testflight: argumento desconocido: $1" >&2; return 2 ;;
    esac
  done
  if ! [[ "$VERSION" =~ ^(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})$ ]]; then
    echo "ios-testflight: --version debe ser MAYOR.MENOR.PARCHE (p. ej. 1.2.2)" >&2; return 2
  fi
  if ! [[ "$BUILD" =~ ^[1-9][0-9]*$ ]]; then
    echo "ios-testflight: --build debe ser un entero positivo" >&2; return 2
  fi
  if [ -z "${AF_RELEASE_APPLICATION_ID:-}" ]; then
    echo "ios-testflight: falta AF_RELEASE_APPLICATION_ID" >&2; return 2
  fi
  if [ "${AF_RELEASE_APPLICATION_ID}" = "com.amazonfill.dev" ]; then
    echo "ios-testflight: el ID provisional nunca va a un release (regla dura 6)" >&2; return 2
  fi
  if ! [[ "${AF_IOS_TEAM_ID:-}" =~ ^[A-Z0-9]{10}$ ]]; then
    echo "ios-testflight: falta AF_IOS_TEAM_ID (10 caracteres)" >&2; return 2
  fi
  return 0
}

self_test() {
  local fails=0
  expect() { # codigo esperado, entorno, argumentos...
    local want="$1" env="$2"; shift 2
    ( eval "$env"; parse "$@" ) >/dev/null 2>&1; local got=$?
    if [ "$got" != "$want" ]; then echo "FALLA: [$env] $* -> $got (esperado $want)"; fails=$((fails+1)); fi
  }
  local ok='export AF_RELEASE_APPLICATION_ID=com.example.app AF_IOS_TEAM_ID=ABCDE12345'
  expect 0 "$ok" --version 1.2.2 --build 3
  expect 2 "$ok" --version 1.2 --build 3
  expect 2 "$ok" --version 1.2.2 --build 0
  expect 2 "$ok" --version 1.2.2
  expect 2 "$ok" --version 1.2.2 --build 3 --nada
  expect 2 'export AF_IOS_TEAM_ID=ABCDE12345; unset AF_RELEASE_APPLICATION_ID' --version 1.2.2 --build 3
  expect 2 'export AF_RELEASE_APPLICATION_ID=com.amazonfill.dev AF_IOS_TEAM_ID=ABCDE12345' --version 1.2.2 --build 3
  expect 2 'export AF_RELEASE_APPLICATION_ID=com.example.app; unset AF_IOS_TEAM_ID' --version 1.2.2 --build 3
  if [ $fails -eq 0 ]; then echo "self-test OK"; return 0; fi
  echo "self-test: $fails fallos"; return 1
}

if [ "${1:-}" = "--self-test" ]; then self_test; exit $?; fi
parse "$@" || exit 2

ROOT="$(pwd)"
if [ ! -f "$ROOT/ProjectSettings/ProjectVersion.txt" ]; then
  echo "ios-testflight: lanzalo desde la raiz del repositorio" >&2; exit 2
fi
mkdir -p Logs Builds/iOS
XCODE_DIR="$ROOT/Builds/iOS/XcodeRelease"
ARCHIVE="$ROOT/Builds/iOS/Tintalu-$VERSION-$BUILD.xcarchive"
EXPORT_DIR="$ROOT/Builds/iOS/export"

if [ $SKIP_UNITY -eq 0 ]; then
  if [ ! -x "$UNITY" ]; then echo "ios-testflight: no encuentro el Editor: $UNITY" >&2; exit 2; fi
  echo "== export de Unity (release $VERSION ($BUILD)) =="
  "$UNITY" -batchmode -nographics -quit -buildTarget iOS -projectPath "$ROOT" -logFile "$ROOT/Logs/build-ios-release.log" \
    -executeMethod AF.EditorTools.BuildIos.ExportXcodeRelease -afVersionName "$VERSION" -afBuildNumber "$BUILD"
  code=$?
  grep -E "\[AF.BuildIos\] (OK|FALLO|RELEASE|release:)" "$ROOT/Logs/build-ios-release.log" | tail -5
  if [ $code -ne 0 ] || ! grep -q "\[AF.BuildIos\] OK: Builds/iOS/XcodeRelease" "$ROOT/Logs/build-ios-release.log"; then
    echo "ios-testflight: FALLO el export de Unity (codigo $code)" >&2; exit 4
  fi
fi

if [ -d "$XCODE_DIR/Unity-iPhone.xcworkspace" ]; then
  SRC=(-workspace "$XCODE_DIR/Unity-iPhone.xcworkspace")
else
  SRC=(-project "$XCODE_DIR/Unity-iPhone.xcodeproj")
fi

echo "== xcodebuild archive =="
rm -rf "$ARCHIVE"
xcodebuild archive "${SRC[@]}" -scheme Unity-iPhone -configuration Release -destination "generic/platform=iOS" \
  -archivePath "$ARCHIVE" -allowProvisioningUpdates DEVELOPMENT_TEAM="$AF_IOS_TEAM_ID" CODE_SIGN_STYLE=Automatic \
  > "$ROOT/Logs/ios-archive.log" 2>&1
code=$?
tail -3 "$ROOT/Logs/ios-archive.log"
if [ $code -ne 0 ]; then echo "ios-testflight: FALLO archive (codigo $code); lee Logs/ios-archive.log" >&2; exit 5; fi

DEST=export
[ $UPLOAD -eq 1 ] && DEST=upload
OPTS="$ROOT/Builds/iOS/ExportOptions.plist"
cat > "$OPTS" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>method</key><string>app-store-connect</string>
  <key>destination</key><string>$DEST</string>
  <key>teamID</key><string>$AF_IOS_TEAM_ID</string>
  <key>signingStyle</key><string>automatic</string>
  <key>uploadSymbols</key><true/>
  <key>manageAppVersionAndBuildNumber</key><false/>
  <key>testFlightInternalTestingOnly</key><true/>
</dict>
</plist>
PLIST

echo "== xcodebuild -exportArchive (destination: $DEST) =="
rm -rf "$EXPORT_DIR"
xcodebuild -exportArchive -archivePath "$ARCHIVE" -exportOptionsPlist "$OPTS" -exportPath "$EXPORT_DIR" -allowProvisioningUpdates \
  > "$ROOT/Logs/ios-export.log" 2>&1
code=$?
tail -5 "$ROOT/Logs/ios-export.log"
if [ $code -ne 0 ]; then echo "ios-testflight: FALLO exportArchive (codigo $code); lee Logs/ios-export.log" >&2; exit 6; fi
echo "ios-testflight: OK ($DEST) $VERSION ($BUILD)"
exit 0
