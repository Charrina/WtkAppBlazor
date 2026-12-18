<div align="center">

# 🤸 WtkBlazorApp

**Wettkampfverwaltung für Turnveranstaltungen – vom Teilnehmer bis zur Urkunde.**

![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Blazor](https://img.shields.io/badge/Blazor-Server-512BD4?logo=blazor&logoColor=white)
![SQLite](https://img.shields.io/badge/SQLite-003B57?logo=sqlite&logoColor=white)
![Plattform](https://img.shields.io/badge/Plattform-Windows%20%7C%20Linux-informational)
![Lizenz](https://img.shields.io/badge/Lizenz-AGPL--3.0-blue)

<!-- Hero-Screenshot / GIF -->
![WtkBlazorApp Übersicht](_files/readme_resources/hero.gif)

</div>

---

## ✨ Was ist WtkBlazorApp?

WtkBlazorApp ist eine Web-Anwendung zur Organisation und Durchführung von
Turnwettkämpfen. Veranstaltungen anlegen, Teilnehmer und Vereine erfassen,
Riegen einteilen, Ergebnisse live eintragen und am Ende Listen und Urkunden
drucken – alles in einer App, die lokal läuft und im Netzwerk von mehreren
Geräten (z. B. Kampfrichter-Tablets) gleichzeitig genutzt werden kann.

## 🚀 Funktionen

| | Funktion | Beschreibung |
|---|---|---|
| 📅 | **Veranstaltungen** | Veranstaltungen anlegen (auch per GymNet-Import) und Stammdaten pflegen |
| 🏆 | **Wettkämpfe & Disziplinen** | Wettkämpfe, Altersklassen, Disziplinen, etc. konfigurieren |
| 👥 | **Teilnehmer & Vereine** | Teilnehmer- und Vereinsverwaltung mit Excel-Import |
| 🔄 | **Riegen & Riegenlauf** | Riegen einteilen und den Durchlauf über Gerätekreise planen |
| ✍️ | **Ergebniserfassung** | Wertungen direkt an den Geräten erfassen – parallel auf mehreren Geräten |
| 📊 | **Live-Dashboard** | Aktuelle Ergebnisse anzeigen |
| 🖨️ | **Listen & Urkunden** | Ergebnislisten als PDF und Urkunden mit eigenem Design-Editor |
| 🔐 | **Benutzerverwaltung** | Benutzer einladen (inkl. QR-Code) und Rechte verwalten |

## 📸 Screenshots

### Veranstaltung anlegen
![Veranstaltung anlegen](_files/readme_resources/veranstaltung-anlegen.png)

### Teilnehmer erfassen
![Teilnehmer](_files/readme_resources/teilnehmer.png)

### Riegeneinteilung & Riegenlauf
![Riegen](_files/readme_resources/riegen.png)

### Ergebniserfassung
![Ergebnisse](_files/readme_resources/ergebnisse.gif)

### Live-Dashboard
![Dashboard](_files/readme_resources/dashboard.png)

### Urkunden-Designer
![Urkunden](_files/readme_resources/urkunden.gif)

## 📦 Installation

### Windows
Den aktuellen Installer (`Setup.exe`) von der
[Releases-Seite](https://github.com/Charrina/WtkAppBlazor/tree/main/publish/Windows/output) herunterladen und ausführen.
Nach dem Start öffnet sich die App automatisch im Browser.

### Linux
Pakete für Debian/Ubuntu (`.deb`), Fedora/RHEL/openSUSE (`.rpm`) sowie ein
portables Archiv (`.tar.gz`) stehen auf der [Releases-Seite](https://github.com/Charrina/WtkAppBlazor/tree/main/publish/Linux/output) bereit.

```bash
sudo apt install ./wtkapp_<version>_amd64.deb
```

Nach der Installation findet sich der Starter im Anwendungsmenü.

### Zugriff im Netzwerk
Die App läuft auf Port 80 und ist unter `http://localhost` bzw. über die
IP-Adresse des Rechners von anderen Geräten im Netzwerk erreichbar
(Firewall-Freigabe für TCP-Port 80 vorausgesetzt).

## 🛠️ Technik

- [ASP.NET Core Blazor](https://learn.microsoft.com/aspnet/core/blazor) (.NET 10)
- [Entity Framework Core](https://learn.microsoft.com/ef/core/) mit SQLite
- [QuestPDF](https://www.questpdf.com/) für PDF-Erzeugung
- [ClosedXML](https://github.com/ClosedXML/ClosedXML) für Excel-Import/-Export
- [Bootstrap](https://getbootstrap.com/) für das UI

## 👩‍💻 Für Entwickler

Build-, Packaging- und Debug-Informationen (Linux-Pakete, Testseiten,
Simulationen usw.) befinden sich in der **[Entwickler-Dokumentation](DEV_README.md)**.

## 📄 Lizenz

Dieses Projekt steht unter der [GNU Affero General Public License v3.0](LICENSE).
