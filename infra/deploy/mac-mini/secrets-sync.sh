#!/usr/bin/env bash
# Trae los secretos de Tintalú del Infisical de la Mac mini a ./secrets (archivos 600) y reinicia la API.
# Uso (desde esta carpeta): ./secrets-sync.sh            # usa AF_ENV del .env (dev | prod)
#
# Necesita, una vez (docs/dev/backend-mac-mini.md §2.3):
#   - en Infisical, el proyecto de Tintalú con los secretos PLAY_SERVICE_ACCOUNT_JSON, FIREBASE_ADMIN_JSON y, si el
#     conector va en contenedor, CLOUDFLARE_TUNNEL_TOKEN, en el entorno dev o prod;
#   - una identidad de máquina (Universal Auth) con solo lectura en ese proyecto; su client id y secret en el llavero
#     de macOS: security add-generic-password -a "$USER" -s tintalu-infisical-client-id -w
#              security add-generic-password -a "$USER" -s tintalu-infisical-client-secret -w
#   - en .env: INFISICAL_PROJECT_ID=<id del proyecto> (no es secreto).
# Nunca imprime ningún valor. Códigos: 0 bien · 1 fallo · 2 falta configuración.
set -uo pipefail
cd "$(dirname "$0")"

[ -f .env ] || { echo "Falta .env" >&2; exit 2; }
env_of() { grep -E "^$1=" .env | tail -1 | cut -d= -f2-; }
AF_ENV="$(env_of AF_ENV)"
PROJECT_ID="$(env_of INFISICAL_PROJECT_ID)"
[ "$AF_ENV" = dev ] || [ "$AF_ENV" = prod ] || { echo "AF_ENV debe ser dev o prod en .env" >&2; exit 2; }
[ -n "$PROJECT_ID" ] || { echo "Falta INFISICAL_PROJECT_ID en .env" >&2; exit 2; }
command -v infisical >/dev/null || { echo "Falta la CLI de Infisical" >&2; exit 2; }

# Infisical propio de la Mac (solo en el loopback).
export INFISICAL_DOMAIN="${INFISICAL_DOMAIN:-http://127.0.0.1:8090/api}"
export INFISICAL_API_URL="$INFISICAL_DOMAIN"
CLIENT_ID="$(security find-generic-password -a "$USER" -s tintalu-infisical-client-id -w 2>/dev/null)" || { echo "Falta tintalu-infisical-client-id en el llavero" >&2; exit 2; }
CLIENT_SECRET="$(security find-generic-password -a "$USER" -s tintalu-infisical-client-secret -w 2>/dev/null)" || { echo "Falta tintalu-infisical-client-secret en el llavero" >&2; exit 2; }
TOKEN="$(infisical login --method=universal-auth --client-id="$CLIENT_ID" --client-secret="$CLIENT_SECRET" --plain --silent 2>/dev/null)" || { echo "No se pudo entrar en Infisical" >&2; exit 1; }
unset CLIENT_SECRET

umask 077
mkdir -p secrets
chmod 700 secrets
fetch() { # $1 nombre en Infisical · $2 archivo · $3 obligatorio (1) u opcional (0)
  local tmp
  tmp="$(mktemp secrets/.tmp.XXXXXX)"
  if infisical secrets get "$1" --token="$TOKEN" --projectId="$PROJECT_ID" --env="$AF_ENV" --plain --silent >"$tmp" 2>/dev/null && [ -s "$tmp" ]; then
    mv "$tmp" "secrets/$2"
    chmod 600 "secrets/$2"
    echo "ok: secrets/$2"
  else
    rm -f "$tmp"
    if [ "$3" = 1 ]; then echo "falta $1 en Infisical ($AF_ENV)" >&2; return 1; fi
    echo "sin $1 (opcional)"
  fi
}
status=0
fetch PLAY_SERVICE_ACCOUNT_JSON play.json "$([ "$AF_ENV" = prod ] && echo 1 || echo 0)" || status=1
fetch FIREBASE_ADMIN_JSON firebase-admin.json 1 || status=1
fetch CLOUDFLARE_TUNNEL_TOKEN tunnel-token 0 || status=1
unset TOKEN
[ "$status" = 0 ] || exit 1

# Las funciones guardan los secretos 5 minutos; reiniciar los aplica ya.
docker compose restart api >/dev/null && echo "api reiniciada"
