#!/usr/bin/env bash
# Synthetic cluster only; use a unique directory, local Unix socket and no TCP.
set -euo pipefail
export LC_ALL=C
PGBIN=${PGBIN:-$(pg_config --bindir)}
PGSHARE=${PGSHARE:-$(pg_config --sharedir)}
root=$(mktemp -d /tmp/alrabee-pitr-data-XXXXXX)
source="$root/source"; restored="$root/restored"; archive="$root/archive"; socket="$root/socket"
mkdir "$archive" "$socket"
cleanup(){
  for data in "$source" "$restored"; do
    if [[ -f "$data/postmaster.pid" ]]; then "$PGBIN/pg_ctl" -D "$data" -m fast -w stop >/dev/null 2>&1 || true; fi
  done
  rm -rf "$root"
}
trap cleanup EXIT
port=55467
start(){ "$PGBIN/pg_ctl" -D "$1" -l "$root/postgres.log" -o "-h '' -k $socket -p $port" -w start >/dev/null; }
stop(){ "$PGBIN/pg_ctl" -D "$1" -m fast -w stop >/dev/null; }
sql(){
  printf '%s\n' "$1" > "$root/query.sql"
  local result
  result=$("$PGBIN/pgbench" -h "$socket" -p "$port" -U qa_owner -d postgres -n -c 1 -t 1 -f "$root/query.sql") || return 1
  grep -Eq 'number of transactions actually processed: 1/1' <<< "$result" || return 1
  grep -Eq 'number of failed transactions: 0 ' <<< "$result" || return 1
}
"$PGBIN/initdb" -D "$source" -L "$PGSHARE" -U qa_owner --auth=trust --locale=C.UTF-8 --encoding=UTF8 >/dev/null
cat >> "$source/postgresql.conf" <<CONF
archive_mode = on
archive_command = 'test ! -f $archive/%f && cp %p $archive/%f'
wal_level = replica
CONF
start "$source"
sql 'CREATE TABLE synthetic_pitr(id integer PRIMARY KEY); INSERT INTO synthetic_pitr VALUES (1);'
stop "$source"
cp -a "$source" "$restored"
start "$source"
sql "INSERT INTO synthetic_pitr VALUES (2); SELECT pg_create_restore_point('alrabee_qa_target'); INSERT INTO synthetic_pitr VALUES (3); SELECT pg_switch_wal();"
# Wait until all ready WAL segments have been archived; never assume a fixed delay.
for ((i=0;i<30;i++)); do
  if ! compgen -G "$source/pg_wal/archive_status/*.ready" >/dev/null && compgen -G "$archive/????????????????????????" >/dev/null; then break; fi
  sleep 1
done
if compgen -G "$source/pg_wal/archive_status/*.ready" >/dev/null; then echo 'WAL archiving did not finish' >&2; exit 1; fi
compgen -G "$archive/????????????????????????" >/dev/null
sql "DO \$\$ BEGIN IF (SELECT count(*) FROM synthetic_pitr) <> 3 THEN RAISE EXCEPTION 'source marker missing'; END IF; END \$\$;"
stop "$source"
cat >> "$restored/postgresql.conf" <<CONF
restore_command = 'cp $archive/%f %p'
recovery_target_name = 'alrabee_qa_target'
recovery_target_action = 'promote'
archive_mode = off
CONF
touch "$restored/recovery.signal"
start "$restored"
# pg_ctl accepts read-only startup; wait for recovery promotion.
for ((i=0;i<30;i++)); do
  if sql "DO \$\$ BEGIN IF pg_is_in_recovery() THEN RAISE EXCEPTION 'recovering'; END IF; END \$\$;" 2>/dev/null; then break; fi
  sleep 1
done
sql "DO \$\$ BEGIN IF pg_is_in_recovery() OR (SELECT array_agg(id ORDER BY id) FROM synthetic_pitr) IS DISTINCT FROM ARRAY[1,2] THEN RAISE EXCEPTION 'incorrect point-in-time recovery'; END IF; END \$\$;"
echo 'QA06_PITR passed: archived WAL replay, marker before restore point recovered, marker after restore point absent, source kept intact.'
