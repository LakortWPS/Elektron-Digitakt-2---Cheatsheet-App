# Digitakt II Companion für Windows 11 — Architektur- und UI-Plan

**Stand:** 24.12.2026  
**Zweck:** Offline nutzbare Referenz-App für Digitakt II Shortcuts, Workflows und Tipps, mit Quellen- und Versionsnachweis. Diese App steuert das Gerät nicht und behauptet keine MIDI-/USB-Integration.

## 1. Produktumfang

- Volltextsuche und Filter nach Kategorie, Modus, Quelle, Manualstatus und Gerätekontext.
- Shortcut-Karten mit Tastenfolge, Voraussetzungen/Kontext, Schrittfolge, OS-Version und Verifikationsbadge.
- Tipprichtlinien inklusive Quellenunterscheidung: „Handbuch belegt“, „teilweise belegt“ oder „im Handbuch nicht gefunden“.
- Detailansicht mit Cheatsheet-Seite sowie gedruckter Manualseite und Abschnitt. Unbestätigte Teile ausdrücklich sichtbar machen.
- Datenimport/Export über versioniertes JSON; Datenbank und Schema sind die ausgelieferten Quelldaten.
- Lokale Suche ohne Netzwerkverbindung; keine Analytics, keine Konten, keine externen API-Abhängigkeiten.

## 2. Empfohlener Windows-Stack

- **Desktop-Shell:** .NET 8/9 + WPF (Windows 11, stabile Systemintegration, einfache MSI/MSIX-Verpackung). Alternativ WinUI 3 nur bei Bedarf an moderner Fluent-UI-Integration.
- **UI-Architektur:** MVVM; Views (Suche, Liste, Detail, Einstellungen) getrennt von ViewModels und Datenzugriff.
- **Daten:** JSON als austauschbares Quellformat, beim Start validieren und in ein indiziertes In-Memory-Modell laden. Für diese kleine Referenzsammlung zunächst kein SQLite erforderlich; bei Wachstum SQLite FTS5 als optionaler Cache.
- **Validierung:** JSON Schema Draft 2020-12 vor Import/Build prüfen; zusätzlich IDs eindeutig, Referenzseiten > 0, Status aus erlaubter Menge.
- **Lokale Dateien:** App-Ressourcen schreibgeschützt; Benutzermarkierungen/Favoriten separat unter `%LocalAppData%\DigitaktIICompanion\` und nie in die Quelldaten zurückschreiben.
- **Verteilung:** signierter MSIX oder MSI, x64; offlinefähiges Installationspaket und portable ZIP als spätere Option.

## 3. Informationsarchitektur / UI

### Hauptfenster

1. **Kopfzeile:** „Digitakt II Companion“; sichtbare Quellen-Badges „Cheatsheet 1.15p“ und „Manual OS 1.17“.
2. **Suche:** sofortige Volltextsuche über Titel, Shortcut, Erklärung, Kategorie und Quellenhinweis; `Ctrl+K` fokussiert das Suchfeld.
3. **Filterleiste:** Kategorie, Itemtyp (Shortcut/Workflow/Tipp/Legende), Manualstatus, cheatsheet page; Filter als Chips mit „Zurücksetzen“.
4. **Ergebnisliste:** Titel, Tastenfolge/Workflow-Kurztext, Kategorie und Status-Badge. Tastaturbedienbar, Pfeiltasten ändern Selektion, `Enter` öffnet Details.
5. **Detailbereich:** vollständige Beschreibung, Kontext/Voraussetzungen, Manualverweis mit gedruckten Seiten/Abschnitt, Quelle/Version und Unsicherheitshinweis. Fehlende Verifikation nicht durch affirmative UI-Farben verschleiern.
6. **Favoriten/Zuletzt angesehen:** lokal gespeicherte persönliche Auswahl.

### Statusdarstellung

- **Verifiziert:** neutral-grünes Icon und Text; bedeutet ausdrücklich, dass das Manual den Inhalt oder eine klare Entsprechung belegt.
- **Teilweise verifiziert:** amberfarbenes Icon und sichtbarer Unsicherheitstext.
- **Nicht gefunden:** neutrales graues Icon; Tooltip: „Im geprüften Manual nicht gefunden; kein Gegenbeweis“.
- Status nie nur über Farbe vermitteln; Badge enthält Text/Screenreader-Label.

### Accessibility

- Windows High Contrast und System-Schriftgrößen beachten; Tastaturfokus deutlich sichtbar.
- Kontrast WCAG AA anstreben; keine essentiellen Informationen nur durch Farbe.
- Symbolische Geräte-Tasten als Text/Tag plus verständliche Namen darstellen, z. B. `FUNC` + `PAGE`.

## 4. Datenfluss und Module

`JSON-Datei → Schema-/Integritätsprüfung → Repository → Suchindex → ViewModel → UI`

- `KnowledgeRepository`: lädt Quellen und Items und stellt Filter-/Suchmethoden bereit.
- `SchemaValidator`: prüft JSON-Schema, IDs und Seitenreferenzen; Importfehler mit Pfad/Zeile melden.
- `SearchService`: case-insensitive, diakritik-resiliente Suche; gewichtet Titel und Tastenfolge über Beschreibung.
- `PreferencesStore`: Favoriten und letzte Filter getrennt im AppData-Verzeichnis.
- `SourceLinkService`: öffnet optional ein vom Nutzer rechtmäßig bereitgestelltes lokales OS-1.17-PDF unter `Data\DigitaktII_User_Manual_OS1.17.pdf` mit Seitenfragment; PDF wird wegen des Copyright-Hinweises nicht mitgeliefert. Bei fehlender Datei bleibt Seiten-/Abschnittsangabe sichtbar und die UI erklärt den erwarteten Dateinamen.
- `UpdateService`: in MVP nicht vorhanden; keine automatische Webverbindung. Aktualisierungen über manuell installierte App-/Datenversionen.

## 5. JSON-Modell (normativ)

Die ausführbare Spezifikation liegt in `digitakt_ii_companion_schema.json`; Beispieldatenbank in `digitakt_ii_companion_database.json`.

### Top-Level

- `database_id`, `database_version`, `language`, `description`
- `sources[]`: `source_id`, `filename`, `type`, `version`, `page_count`, optional `author_credit`, `page_convention`
- `status_definitions`: Erläuterung der drei Statuswerte
- `coverage`: extrahierte Eintragszahl und Statuszahlen
- `items[]`: strukturierte Cheatsheet-Einträge

### Item

- `id`: stabile slugartige ID
- `title`, `category`, `item_type`: `shortcut | tip | copy_workflow | legend`
- `claim`: originalgetreue, deutsch formulierte Inhaltsaussage; Tastensequenzen nicht ergänzen, wenn im Ausgangs-PDF nicht lesbar
- `action` und `steps[]`: ausführbare Kurzbeschreibung und schrittweise, quellennah strukturierte Folge; bei Tipps bleiben Anwendungshinweise als Cheatsheet-Aussage gekennzeichnet
- `cheatsheet_version`, `cheatsheet_page`
- `manual_cross_reference`: `manual_version`, `status` (`verified | partial | not-found`), `printed_pages[]`, `section`, `uncertainty` (immer explizit als Text, bei fehlender Unsicherheit leer)

### Beispiel

```json
{
  "id": "temp-save",
  "title": "Pattern temporär speichern",
  "category": "Speichern",
  "item_type": "shortcut",
  "claim": "FUNC + YES",
  "action": "Pattern temporär speichern",
  "steps": ["FUNC + YES drücken."],
  "cheatsheet_version": "1.15p",
  "cheatsheet_page": 1,
  "manual_cross_reference": {
    "manual_version": "OS 1.17",
    "status": "verified",
    "printed_pages": [49, 50, 89],
    "section": "10.8.6 TEMPORARY SAVE AND RELOAD PATTERN COMMANDS",
    "uncertainty": ""
  }
}
```

## 6. Qualitätssicherung

- Build bricht bei ungültigem JSON, Schemafehlern oder doppelten IDs ab.
- Unit-Tests: Statuszählungen summieren zu `coverage.cheatsheet_items_extracted`; `not-found`-Einträge dürfen nicht wie verifiziert formuliert sein; optionale Unsicherheit sichtbar rendern.
- UI-Tests: Suche, Filterkombinationen, Tastaturnavigation, Skalierung/High Contrast und offline Start.
- Quellenprüfung: Manualreferenzen verwenden gedruckte Seitennummern des OS-1.17-Handbuchs und Abschnittsüberschrift; Versionsdifferenz Cheatsheet 1.15p stets sichtbar.
- App darf keine Schreib-/Steueraktion am angeschlossenen Digitakt II auslösen.

## 7. Grenzen und offene Punkte

- Das Cheatsheet stammt aus v1.15p, das offizielle Handbuch aus OS 1.17; einzelne Tastenkombinationen oder Optionen können sich zwischen Versionen unterscheiden.
- Ein „nicht gefunden“-Status ist kein Beweis, dass ein Shortcut nicht funktioniert. Er bedeutet ausschließlich, dass die konkrete Behauptung in den geprüften OS-1.17-Handbuchstellen nicht belegt ist.
- Die in der JSON-Datenbank ausgewiesenen 92 Einträge sind das Inventar der Cheatsheet-Kurzbefehle, Workflows, Tipps und Legendenpunkte (2 PDF-Seiten). Zusammengesetzte Hinweise wurden soweit möglich in atomare Einträge geteilt; jeder Eintrag hält Cheatsheet-Seite, Kategorie, Aktion, Schritte und Manualstatus fest. Die Eintragszahl ist kein Anspruch, dass das PDF genau 92 optisch abgegrenzte Bullet Points enthält.
- Vor einer öffentlichen Weitergabe müssen Urheberrecht, Markenhinweise und Lizenzbedingungen des Cheatsheets und Handbuchs geprüft werden; die Datenbank fasst Inhalte zusammen und ersetzt die Originalquellen nicht.
