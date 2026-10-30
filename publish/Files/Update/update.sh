#!/bin/sh
# Update-Skript fuer WtkApp (Linux). Wird von UpdateInstallService aus dem entpackten Archiv
# der neuen Version gestartet. Parameter-Reihenfolge nicht aendern, nur optionale anhaengen.
# Aufruf: sh update.sh <app_pid> <quelle> <ziel> <exe> <elevate 0|1> [log]
app_pid="$1"
quelle="$2"
ziel="$3"
exe="$ziel/$4"
elevate="$5"
log="${6:-/tmp/wtkapp-update.log}"

exec >>"$log" 2>&1

i=0
while kill -0 "$app_pid" 2>/dev/null && [ "$i" -lt 120 ]; do sleep 1; i=$((i + 1)); done
sleep 1

sudo=""
[ "$elevate" = "1" ] && sudo="pkexec"

# Kopieren und die Capability fuer Port 80 neu setzen (geht beim Ueberschreiben verloren).
if $sudo sh -c 'cp -a "$1"/. "$2"/ && chmod 755 "$3" && (command -v setcap >/dev/null && setcap cap_net_bind_service=+ep "$3" || true)' sh "$quelle" "$ziel" "$exe"; then
    echo "Update erfolgreich kopiert."
else
    echo "Update fehlgeschlagen."
fi

cd "$ziel" && nohup "$exe" >>"$log" 2>&1 </dev/null &
command -v xdg-open >/dev/null && (sleep 5; xdg-open http://localhost/ >/dev/null 2>&1) &
