#!/usr/bin/env bash
set -euo pipefail

# Install this file as root-owned /usr/local/sbin/community-apply-ci-update.
# The deploy SSH key is restricted to invoking that command through sudo.
runtime_dir=/home/charged/CodeProjects/CommUnity/pi-runtime
secret_file="$runtime_dir/secrets/db-connection.txt"
service=community-api.service

cd "$runtime_dir"
exec 9>/run/community-api-update.lock
flock -n 9 || { echo 'Another API update is in progress.' >&2; exit 1; }
sudo -u charged -- touch "$runtime_dir/.api-update.lock"
exec 8<"$runtime_dir/.api-update.lock"
flock -n 8 || { echo 'A manual API update is in progress.' >&2; exit 1; }

[[ -d "$runtime_dir/api" && ! -L "$runtime_dir/api" ]] || { echo 'Current API directory is missing.' >&2; exit 1; }
[[ -f "$secret_file" ]] || { echo 'Database secret file is missing.' >&2; exit 1; }
systemctl cat "$service" >/dev/null

stage_dir=$(sudo -u charged -- mktemp -d "$runtime_dir/api-next.XXXXXX")
backup_dir=''
service_stopped=0

restore_on_error() {
    status=$?
    trap - EXIT
    if (( status != 0 )); then
        if [[ -n "$backup_dir" && -d "$backup_dir" ]]; then
            systemctl stop "$service" || true
            if [[ -d "$runtime_dir/api" ]]; then
                mv "$runtime_dir/api" "$runtime_dir/api-failed-$(date +%Y%m%d%H%M%S)"
            fi
            mv "$backup_dir" "$runtime_dir/api"
            systemctl start "$service" || true
            echo 'The previous API files were restored. Database migrations are not rolled back.' >&2
        elif (( service_stopped )); then
            systemctl start "$service" || true
        fi
        if [[ -d "$stage_dir" ]]; then
            rm -rf -- "$stage_dir"
        fi
    fi
    exit "$status"
}
trap restore_on_error EXIT

# Archive contents and migration code execute as the existing API service user.
# The helper uses root only to switch the service and move the prepared release.
sudo -u charged -- tar -xzf - -C "$stage_dir"
sudo -u charged -- test -f "$stage_dir/CommUnity.Api"
sudo -u charged -- test ! -L "$stage_dir/CommUnity.Api"
sudo -u charged -- chmod +x "$stage_dir/CommUnity.Api"
sudo -u charged -- env ASPNETCORE_ENVIRONMENT=Production DatabaseSecretFile="$secret_file" \
    "$stage_dir/CommUnity.Api" --migrate

systemctl stop "$service"
service_stopped=1
backup_dir="$runtime_dir/api-backup-$(date +%Y%m%d%H%M%S)-$$"
mv "$runtime_dir/api" "$backup_dir"
mv "$stage_dir" "$runtime_dir/api"
systemctl start "$service"
service_stopped=0
sleep 2
systemctl is-active --quiet "$service"

check_status() {
    expected=$1
    label=$2
    shift 2
    status=$(curl --silent --show-error --output /dev/null --write-out '%{http_code}' \
        --max-time 45 "$@")
    if [[ "$status" != "$expected" ]]; then
        echo "$label returned HTTP $status; restoring previous API files." >&2
        return 1
    fi
}

check_status 401 'Login check' --request POST --header 'Content-Type: application/json' \
    --data '{"email":"deployment-check@example.invalid","password":"invalid-password"}' \
    http://127.0.0.1:5121/api/auth/login
check_status 401 'Admin route check' http://127.0.0.1:5121/api/admin/users
check_status 401 'Badge route check' http://127.0.0.1:5121/api/Users/me/badges

trap - EXIT
for old_backup in "$runtime_dir"/api-backup-*; do
    if [[ "$old_backup" != "$backup_dir" && -d "$old_backup" && ! -L "$old_backup" &&
          ${old_backup##*/} =~ ^api-backup-[0-9]{14}-[0-9]+$ ]]; then
        rm -rf -- "$old_backup" || printf 'Could not remove old API backup: %s\n' "$old_backup" >&2
    fi
done

echo 'API updated. Migration and route checks passed.'
