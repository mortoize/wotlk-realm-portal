#!/bin/sh
set -eu
# Certbot deploy hook: only this newly added certificate reloads its nginx site.
[ "${RENEWED_LINEAGE:-}" = /etc/letsencrypt/live/wotlk.ovinet.hu ] || exit 0
/usr/sbin/nginx -t
/bin/systemctl reload nginx
