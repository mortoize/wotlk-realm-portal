#!/usr/bin/env bash
set -euo pipefail
cd /root/wotlk
compose=(docker compose --project-name wotlk --env-file .env --env-file local/portal.images.env -f docker-compose.yaml -f compose.portal.yaml)
case "${1:-status}" in
  status) "${compose[@]}" ps --all ;;
  config) "${compose[@]}" config --quiet ;;
  pull) "${compose[@]}" pull portal-functions portal-web ;;
  up) "${compose[@]}" up -d --no-deps --wait portal-functions portal-web ;;
  *) printf 'Usage: %s [status|config|pull|up]\n' "$0" >&2; exit 2 ;;
esac
