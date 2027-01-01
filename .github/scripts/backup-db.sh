#!/usr/bin/env bash
# Gera um dump criptografado do schema public e comprova que ele restaura.
#   backup-db.sh dump   ARQUIVO   (usa SUPABASE_DB_URL e BACKUP_PASSPHRASE)
#   backup-db.sh verify ARQUIVO   (usa BACKUP_PASSPHRASE)
# Os logs do Actions são públicos neste repositório: não imprima dados do banco.
set -euo pipefail

action="${1:?informe dump ou verify}"
file="${2:?informe o arquivo}"
: "${BACKUP_PASSPHRASE:?Secret BACKUP_PASSPHRASE não configurado.}"
if [ "${#BACKUP_PASSPHRASE}" -lt 32 ]; then
  echo "::error::BACKUP_PASSPHRASE precisa de pelo menos 32 caracteres."
  exit 1
fi

pg_image() { echo "docker.io/library/postgres:$1-alpine"; }

gpg_quiet() {
  gpg --batch --yes --quiet --no-symkey-cache --pinentry-mode loopback --passphrase-fd 3 "$@" 3<<<"$BACKUP_PASSPHRASE"
}

dump() {
  : "${SUPABASE_DB_URL:?Secret SUPABASE_DB_URL não configurado.}"
  export SUPABASE_DB_URL

  # O pg_dump precisa ser da mesma versão do servidor ou mais novo
  local version
  version=$(docker run --rm --network host -e SUPABASE_DB_URL "$(pg_image 17)" \
    sh -c 'psql "$SUPABASE_DB_URL" -v ON_ERROR_STOP=1 -tAc "SELECT current_setting('"'server_version_num'"')::int / 10000"')
  version="${version//[$'\r\n ']/}"
  echo "Postgres $version"

  docker run --rm --network host -e SUPABASE_DB_URL "$(pg_image "$version")" \
    sh -c 'pg_dump "$SUPABASE_DB_URL" --schema=public --format=custom --no-owner --no-privileges' \
    | gpg_quiet --symmetric --cipher-algo AES256 --s2k-digest-algo SHA512 --s2k-count 65011712 --output "$file"
  echo "$version" > "$file.pgversion"
  echo "Backup gerado: $(wc -c < "$file") bytes"
}

verify() {
  local version
  version=$(cat "$file.pgversion")
  container="backup-verify-$$"
  trap 'docker rm -f "$container" >/dev/null 2>&1 || true' EXIT

  docker run -d --name "$container" -e POSTGRES_HOST_AUTH_METHOD=trust "$(pg_image "$version")" >/dev/null
  # Pelo TCP: durante a preparação inicial o servidor só atende no socket local
  for _ in $(seq 30); do
    docker exec "$container" pg_isready -q -h 127.0.0.1 -U postgres && break
    sleep 1
  done

  # Papéis do Supabase que podem ser citados em políticas de RLS
  docker exec "$container" psql -q -U postgres -v ON_ERROR_STOP=1 \
    -c 'CREATE ROLE anon' -c 'CREATE ROLE authenticated' -c 'CREATE ROLE service_role'

  gpg_quiet --decrypt "$file" | docker exec -i "$container" \
    pg_restore -U postgres -d postgres --clean --if-exists --no-owner --no-privileges --exit-on-error

  docker exec "$container" psql -q -U postgres -v ON_ERROR_STOP=1 -tA -o /dev/null -c \
    'SELECT 1 / (SELECT count(*) FROM "Users")::int, (SELECT count(*) FROM "Clients"), (SELECT count(*) FROM "Receipts")'
  echo "Backup restaurado e conferido."
}

case "$action" in
  dump) dump ;;
  verify) verify ;;
  *) echo "Ação inválida: $action"; exit 1 ;;
esac
