# WtkBlazorApp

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
