# WtkBlazorApp

## Linux-Pakete erstellen

Im Verzeichnis `publish/Linux` liegen `publish.bash` und `publish.ps1`.
Beide Skripte veroeffentlichen die App als selbststaendige Linux-x64-Version
und legen ein Debian-Paket (`.deb`), ein RPM-Paket (`.rpm`) sowie ein
portables Archiv (`.tar.gz`) unter `publish/Linux/output` ab. Die
Versionsnummer stammt aus der MSBuild-Eigenschaft `Version` in
[`WtkApp/WtkApp.csproj`](WtkApp/WtkApp.csproj):

```xml
<Version>1.0.0</Version>
```

Beide Skripte lesen die ausgewertete Projektversion mit `dotnet msbuild`
fuer Release und Linux x64. Sie wird fuer Paketmetadaten, Dateinamen und
das Archivverzeichnis verwendet. `WTKAPP_VERSION` wird nicht mehr ausgewertet.

Unter Linux oder WSL mit installiertem .NET 10 SDK, `dpkg-deb`, `rpmbuild`
und `tar`:

```bash
bash publish/Linux/publish.bash
```

Auf Ubuntu oder Debian kann der RPM-Builder mit `sudo apt install rpm`
installiert werden. Das erstellte `.rpm` ist fuer x86_64-Systeme wie Fedora,
RHEL und openSUSE bestimmt.

Unter Windows mit .NET 10 SDK und installiertem WSL samt Linux-Distribution,
in der `dpkg-deb`, `rpmbuild` und `tar` installiert sind:

```powershell
.\publish\Linux\publish.ps1
```

Das PowerShell-Skript verwendet die Standarddistribution von WSL und prueft
die Paketwerkzeuge vor dem Publish. Fehlt dort `rpmbuild`, unter Ubuntu/Debian
einmalig aus PowerShell ausfuehren:

```powershell
wsl --exec sudo apt update
wsl --exec sudo apt install rpm
```

Der RPM-Bau verwendet eine temporaere RPM-Datenbank und benoetigt keine
Root-Rechte. Da bereits veroeffentlichte .NET-Binaerdateien verpackt werden,
wird kein separates RPM-Debug-Paket erzeugt.

Das Debian- und RPM-Paket installiert einen Starter im Anwendungsmenue. Beim
Start wird die App gestartet und der Browser auf `http://localhost` geoeffnet.
Beide Pakete setzen fuer den App-Prozess die Linux-Berechtigung zum Binden an
Port 80. Die App ist damit auch fuer andere Rechner im Netzwerk erreichbar,
sofern die Firewall TCP-Port 80 freigibt. Das portable Archiv enthaelt die
App-Dateien; zum Start muss der Benutzer auf Linux selbst die Berechtigung
zum Binden an Port 80 einrichten.

## Navigation

Bei jedem URL-Wechsel wird in der Veranstaltungsnavigation nur die Menuegruppe
des aktuellen Bereichs geoeffnet; alle anderen Gruppen werden geschlossen.
Das gilt auch fuer zuvor manuell aufgeklappte Gruppen sowie Vor/Zurueck im Browser.
Ohne URL-Wechsel lassen sich die Gruppen weiterhin manuell auf- und zuklappen.
Beim Oeffnen einer Gruppe werden die anderen automatisch geschlossen
(natives HTML-Akkordeon ueber das gemeinsame `name`-Attribut).

## Veranstaltungsdaten

Unter `/einstellungen/veranstaltungsdaten` werden bei geoeffneter Veranstaltung
die Stammdaten angezeigt und beim Verlassen eines Feldes gespeichert.

## Wettkampfdaten

Unter `/einstellungen/wettkampfdaten` werden bei geoeffneter Veranstaltung
die Wettkaempfe ihrer Veranstaltungsdefinition als Tabelle angezeigt.
Ohne geoeffnete Veranstaltung kann im Kopfbereich eine Veranstaltungsdefinition
ausgewaehlt werden, um deren Wettkaempfe einzusehen.
Wettkampfnummer, Wettkampfname, Altersklasse und Geschlecht sind direkt in der
Tabelle bearbeitbar und werden beim Verlassen eines Feldes gespeichert.
Die Aenderungen gelten fuer alle Veranstaltungen mit derselben Definition.
Altersklassen koennen leer bleiben oder als Alter (z. B. `8`) bzw. Bereich
(z. B. `12-13`) zwischen 0 und 99 angegeben werden. Ungueltige Eingaben und
Speicherfehler werden an der jeweiligen Zeile angezeigt.

## Kampfrichtertest

Unter `/debug/kampfrichtertest` startet **Start** die Simulation und **Stopp**
beendet sie. Beim Verlassen der Testseite wird die Simulation ebenfalls beendet.
Auf der Debug-Seite (`/debug`) loescht **Clear** nach einer Bestaetigung alle Ergebnisse der aktuell
geoeffneten Veranstaltung, nicht nur die von der Simulation erzeugten Werte.
Teilnehmer und Veranstaltungsdaten bleiben erhalten. Ohne geoeffnete Veranstaltung
ist **Clear** deaktiviert.

## Riegendurchlauf

Unter `/debug/riegendurchlauf` wird der gespeicherte Riegenlauf geladen.
Je Geraetekreis wird genau ein Kampfgericht pro Geraet angezeigt, unabhaengig
von der Riegenanzahl. Dasselbe Geraet in unterschiedlichen Geraetekreisen hat
jeweils ein eigenes Kampfgericht. Pausenstationen werden nicht bewertet.
Start laedt den gespeicherten Plan und die Teilnehmer neu und beginnt immer bei
Durchgang 1. Die Kampfgerichte bewerten parallel ihre zugeordneten Riegen,
deren Teilnehmer jeweils nacheinander in Startnummernreihenfolge.
Pro Teilnehmer dauert die Bewertung zufaellig 10 bis 30 Sekunden. Anschliessend
wird ein Zufallswert zwischen 0 und 20 gespeichert; bestehende Werte werden
ueberschrieben. Erst wenn alle Kampfgerichte aller Geraetekreise fertig sind,
beginnt der naechste Durchgang. Nach dem letzten Durchgang endet der Lauf.
Die Tabelle zeigt Riege, aktuellen Teilnehmer und Status.
Stopp und das Verlassen der Seite beenden den Lauf; bereits gespeicherte Werte
bleiben erhalten. Ein erneuter Start beginnt wieder bei Durchgang 1.
