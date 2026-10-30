#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd -- "$script_dir/../.." && pwd)"
project_path="$repo_root/WtkApp/WtkApp.csproj"
output_dir="$script_dir/output"

command -v dotnet >/dev/null || { echo "dotnet is required." >&2; exit 1; }
if ! version="$(dotnet msbuild "$project_path" -nologo -getProperty:Version \
    -property:Configuration=Release -property:RuntimeIdentifier=linux-x64 -property:SelfContained=true)"; then
    printf 'Could not read the project version from %s.\n' "$project_path" >&2
    exit 1
fi
version="${version//$'\r'/}"
if [[ ! "$version" =~ ^[0-9][0-9A-Za-z.+:~\-]*$ ]]; then
    printf 'Invalid project Version in %s: %s\n' "$project_path" "$version" >&2
    exit 1
fi

command -v dpkg-deb >/dev/null || { echo "dpkg-deb is required to create the .deb package." >&2; exit 1; }
command -v rpmbuild >/dev/null || { echo "rpmbuild is required to create the .rpm package (install the rpm build tools)." >&2; exit 1; }
command -v tar >/dev/null || { echo "tar is required to create the .tar.gz archive." >&2; exit 1; }

mkdir -p "$output_dir"
work_dir="$(mktemp -d)"
trap 'rm -rf "$work_dir"' EXIT
publish_dir="$work_dir/publish"
package_root="$work_dir/package"
archive_root="$work_dir/archive/WtkApp-${version}-linux-x64"
rpm_topdir="$work_dir/rpmbuild"

dotnet publish "$project_path" \
    --configuration Release \
    --runtime linux-x64 \
    --self-contained true \
    --output "$publish_dir"

mkdir -p "$package_root/DEBIAN" "$package_root/opt/wtkapp" \
    "$package_root/usr/bin" "$package_root/usr/share/applications" "$archive_root"
cp -a "$publish_dir/." "$package_root/opt/wtkapp/"
cp -a "$publish_dir/." "$archive_root/"

cat > "$package_root/DEBIAN/control" <<EOF
Package: wtkapp
Version: $version
Section: web
Priority: optional
Architecture: amd64
Depends: libcap2-bin, xdg-utils
Maintainer: WtkApp
Description: Wettkampfverwaltung als lokale Webanwendung
 Eine lokal gestartete Webanwendung fuer Wettkampfveranstaltungen.
EOF

cat > "$package_root/DEBIAN/postinst" <<'EOF'
#!/bin/sh
set -e
setcap cap_net_bind_service=+ep /opt/wtkapp/WtkApp
EOF

cat > "$package_root/usr/bin/wtkapp" <<'EOF'
#!/bin/sh
set -eu

app=/opt/wtkapp/WtkApp
url=http://localhost/
log_dir="${XDG_STATE_HOME:-$HOME/.local/state}/wtkapp"

if timeout 1 bash -c '</dev/tcp/127.0.0.1/80' 2>/dev/null; then
    xdg-open "$url" >/dev/null 2>&1 &
    exit 0
fi

mkdir -p "$log_dir"
nohup "$app" >>"$log_dir/wtkapp.log" 2>&1 </dev/null &
app_pid=$!

attempt=0
until timeout 1 bash -c '</dev/tcp/127.0.0.1/80' 2>/dev/null; do
    if ! kill -0 "$app_pid" 2>/dev/null; then
        echo "WtkApp konnte nicht gestartet werden. Log: $log_dir/wtkapp.log" >&2
        tail -n 40 "$log_dir/wtkapp.log" >&2 || true
        exit 1
    fi
    attempt=$((attempt + 1))
    if [ "$attempt" -ge 30 ]; then
        echo "WtkApp lauscht nach 30 Sekunden noch nicht auf Port 80. Log: $log_dir/wtkapp.log" >&2
        exit 1
    fi
    sleep 1
done

xdg-open "$url" >/dev/null 2>&1 &
EOF

cat > "$package_root/usr/share/applications/wtkapp.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=WtkApp
Comment=Wettkampfverwaltung starten
Exec=/usr/bin/wtkapp
Icon=applications-internet
Terminal=false
Categories=Office;
EOF

cat > "$archive_root/README-Linux.txt" <<'EOF'
WtkApp fuer Linux x64

Starten:
  ./WtkApp

Die App lauscht auf allen Netzwerkschnittstellen an TCP-Port 80.
Der Start als normaler Benutzer benoetigt die Linux-Dateiberechtigung
cap_net_bind_service. Unterstuetzt das Dateisystem keine Dateicapabilities,
ist stattdessen eine gezielte Systemkonfiguration erforderlich.

Nach dem Start:
  Browser auf demselben Rechner: http://localhost
  Andere Rechner: http://<IP-Adresse-des-Linux-Rechners>

Die Firewall des Linux-Rechners muss TCP-Port 80 freigeben.
EOF

find "$package_root" -type d -exec chmod 755 {} +
find "$package_root" -type f -exec chmod 644 {} +
find "$archive_root" -type d -exec chmod 755 {} +
find "$archive_root" -type f -exec chmod 644 {} +
chmod 755 "$package_root/DEBIAN/postinst" "$package_root/usr/bin/wtkapp" \
    "$package_root/opt/wtkapp/WtkApp" "$archive_root/WtkApp"

deb_path="$output_dir/wtkapp_${version}_amd64.deb"
archive_path="$output_dir/WtkApp_${version}_linux-x64.tar.gz"
rpm_path="$output_dir/wtkapp_${version}_x86_64.rpm"
rm -f "$deb_path" "$rpm_path" "$archive_path"
dpkg-deb --build --root-owner-group "$package_root" "$deb_path"
tar -czf "$archive_path" -C "$work_dir/archive" "WtkApp-${version}-linux-x64"

mkdir -p "$rpm_topdir/BUILD" "$rpm_topdir/BUILDROOT" "$rpm_topdir/RPMS" \
    "$rpm_topdir/SOURCES" "$rpm_topdir/SPECS" "$rpm_topdir/SRPMS" "$rpm_topdir/rpmdb" "$work_dir/rpm-payload"
cp -a "$package_root/opt" "$package_root/usr" "$work_dir/rpm-payload/"
tar -czf "$rpm_topdir/SOURCES/wtkapp-payload.tar.gz" -C "$work_dir/rpm-payload" .
rpm_version="${version//:/_}"
rpm_version="${rpm_version//-/~}"
cat > "$rpm_topdir/SPECS/wtkapp.spec" <<EOF
%global debug_package %{nil}

Name: wtkapp
Version: $rpm_version
Release: 1%{?dist}
Summary: Wettkampfverwaltung als lokale Webanwendung
License: AGPL-3.0-only
BuildArch: x86_64
Requires: libcap
Requires: xdg-utils
Source0: wtkapp-payload.tar.gz

%description
Eine lokal gestartete Webanwendung fuer Wettkampfveranstaltungen.

%prep
%setup -q -c -T
tar -xzf %{SOURCE0}

%install
mkdir -p %{buildroot}
cp -a opt usr %{buildroot}/

%post
setcap cap_net_bind_service=+ep /opt/wtkapp/WtkApp

%files
/opt/wtkapp
/usr/bin/wtkapp
/usr/share/applications/wtkapp.desktop
EOF
rpmbuild --define "_topdir $rpm_topdir" --define "_dbpath $rpm_topdir/rpmdb" --define "_build_name_fmt %{NAME}_%{VERSION}-%{RELEASE}.%{ARCH}.rpm" \
    -bb "$rpm_topdir/SPECS/wtkapp.spec"
rpm_built="$(find "$rpm_topdir/RPMS" -type f -name '*.rpm' -print -quit)"
if [[ -z "$rpm_built" ]]; then
    echo "rpmbuild completed without producing an RPM package." >&2
    exit 1
fi
mv "$rpm_built" "$rpm_path"

for file in "$deb_path" "$rpm_path" "$archive_path"; do
    (cd "$output_dir" && sha256sum "$(basename "$file")" > "$(basename "$file").sha256")
done

printf 'Created:\n  %s\n  %s\n  %s\n' "$deb_path" "$rpm_path" "$archive_path"
